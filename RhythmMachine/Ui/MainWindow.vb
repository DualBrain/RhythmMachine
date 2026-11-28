Imports SDL2

Namespace RhythmMachine

  ''' <summary>
  ''' The drum machine window, drawn with SDL2: a header with the transport and the tempo and volume
  ''' sliders, a grid of pads with mute and solo buttons on every row, and a velocity lane for the
  ''' selected row.
  ''' </summary>
  Public Class MainWindow
    Implements IDisposable

    Private Const ClientWidth As Integer = 660
    Private Const ClientHeight As Integer = 408
    Private Const Steps As Integer = RhythmModel.TrackLength
    Private Const GridX As Integer = 150
    Private Const GridY As Integer = 136
    Private Const BarY As Integer = 76
    Private Const LaneHeight As Integer = 60
    Private Const WheelVelocityStep As Integer = 8

    Private _window As IntPtr
    Private _renderer As IntPtr
    Private _font As BitmapFont
    Private _model As RhythmModel
    Private _menu As New MenuStrip()
    Private _run As RunButton
    Private _grid As PadGrid
    Private _lane As VelocityLane
    Private ReadOnly _patterns As New List(Of ToggleButton)
    Private _preset As DropDown
    Private _shuffle As ToggleButton
    Private ReadOnly _names As New List(Of String)
    Private ReadOnly _mute As New List(Of ToggleButton)
    Private ReadOnly _solo As New List(Of ToggleButton)
    Private _tempo As Slider
    Private _volume As Slider
    Private _selected As Integer
    Private _running As Boolean = True
    Private _painting As Boolean
    Private _paintState As Boolean
    Private _laneDragging As Boolean

    ' window geometry: the layout is drawn in ClientWidth x ClientHeight units, scaled to fit the window
    Private _scale As Single = 1.0F
    Private _viewX As Integer
    Private _viewY As Integer
    Private _outW As Integer = ClientWidth
    Private _outH As Integer = ClientHeight
    Private _eventScale As Single = 1.0F
    Private _normalX As Integer
    Private _normalY As Integer
    Private _normalW As Integer
    Private _normalH As Integer
    Private _lastSavedJson As String = ""
    Private _lastSaveTick As UInteger

    Public Sub New(session As SessionData)
      ' first size: what was saved (if it is still on a screen), otherwise the design size scaled for the display's DPI
      Dim dpiScale As Single = 1.0F
      Dim ddpi, hdpi, vdpi As Single
      If SDL.SDL_GetDisplayDPI(0, ddpi, hdpi, vdpi) = 0 AndAlso hdpi > 0 Then dpiScale = hdpi / 96.0F
      Dim w = CInt(Math.Round(ClientWidth * dpiScale))
      Dim h = CInt(Math.Round(ClientHeight * dpiScale))
      Dim x = SDL.SDL_WINDOWPOS_CENTERED
      Dim y = SDL.SDL_WINDOWPOS_CENTERED
      Dim maximized = False
      If session IsNot Nothing AndAlso session.Window IsNot Nothing AndAlso IsOnScreen(session.Window) Then
        w = session.Window.Width
        h = session.Window.Height
        x = session.Window.X
        y = session.Window.Y
        maximized = session.Window.Maximized
      End If

      _window = SDL.SDL_CreateWindow("Drum Machine", x, y, w, h,
                                     SDL.SDL_WindowFlags.SDL_WINDOW_SHOWN Or SDL.SDL_WindowFlags.SDL_WINDOW_RESIZABLE Or SDL.SDL_WindowFlags.SDL_WINDOW_ALLOW_HIGHDPI)
      If _window = IntPtr.Zero Then Throw New InvalidOperationException("SDL_CreateWindow failed: " & SDL.SDL_GetError())
      SDL.SDL_SetWindowMinimumSize(_window, CInt(ClientWidth * 0.7 * dpiScale), CInt(ClientHeight * 0.7 * dpiScale))
      If maximized Then SDL.SDL_MaximizeWindow(_window)
      RememberNormalRect()

      SetIcon(_window)
      UseDarkTitleBar(_window, New Rgb(22, 23, 26), TextBright)

      _renderer = SDL.SDL_CreateRenderer(_window, -1, SDL.SDL_RendererFlags.SDL_RENDERER_ACCELERATED Or SDL.SDL_RendererFlags.SDL_RENDERER_PRESENTVSYNC)
      If _renderer = IntPtr.Zero Then
        _renderer = SDL.SDL_CreateRenderer(_window, -1, SDL.SDL_RendererFlags.SDL_RENDERER_SOFTWARE)
      End If
      If _renderer = IntPtr.Zero Then Throw New InvalidOperationException("SDL_CreateRenderer failed: " & SDL.SDL_GetError())

      _font = New BitmapFont(_renderer)
      _model = New RhythmModel()
      If session Is Nothing Then
        _model.VolumePercent = 80
      Else
        _model.ImportSession(session)
      End If
      BuildLayout()
      UpdateMetrics()
      _lastSavedJson = SessionStore.ToJson(BuildSession())
    End Sub

    ''' <summary>True when the middle of a saved window rectangle lies on one of the connected displays.</summary>
    Private Shared Function IsOnScreen(ws As WindowState) As Boolean
      If ws.Width < 100 OrElse ws.Height < 100 Then Return False
      Dim cx = ws.X + ws.Width \ 2
      Dim cy = ws.Y + ws.Height \ 2
      For i = 0 To SDL.SDL_GetNumVideoDisplays() - 1
        Dim r As SDL.SDL_Rect
        If SDL.SDL_GetDisplayBounds(i, r) = 0 AndAlso Inside(cx, cy, r.x, r.y, r.w, r.h) Then Return True
      Next
      Return False
    End Function

    ''' <summary>Notes the window rectangle while it is neither maximized nor minimized, so that is what gets saved.</summary>
    Private Sub RememberNormalRect()
      Dim flags = SDL.SDL_GetWindowFlags(_window)
      If (flags And (CUInt(SDL.SDL_WindowFlags.SDL_WINDOW_MAXIMIZED) Or CUInt(SDL.SDL_WindowFlags.SDL_WINDOW_MINIMIZED))) <> 0 Then Return
      SDL.SDL_GetWindowPosition(_window, _normalX, _normalY)
      SDL.SDL_GetWindowSize(_window, _normalW, _normalH)
    End Sub

    ''' <summary>Works out how the fixed-size layout is scaled and centred in the window.</summary>
    Private Sub UpdateMetrics()
      Dim winW, winH As Integer
      SDL.SDL_GetWindowSize(_window, winW, winH)
      SDL.SDL_GetRendererOutputSize(_renderer, _outW, _outH)
      _eventScale = If(winW > 0, _outW / CSng(winW), 1.0F)
      _scale = Math.Max(0.1F, Math.Min(_outW / CSng(ClientWidth), _outH / CSng(ClientHeight)))
      _viewX = (_outW - CInt(ClientWidth * _scale)) \ 2
      _viewY = (_outH - CInt(ClientHeight * _scale)) \ 2
      _font.Scale = _scale
    End Sub

    Private Function BuildSession() As SessionData
      Dim data = _model.ExportSession()
      Dim flags = SDL.SDL_GetWindowFlags(_window)
      data.Window = New WindowState With {
        .X = _normalX, .Y = _normalY, .Width = _normalW, .Height = _normalH,
        .Maximized = (flags And CUInt(SDL.SDL_WindowFlags.SDL_WINDOW_MAXIMIZED)) <> 0}
      Return data
    End Function

    ''' <summary>Writes the session file when something changed since the last write.</summary>
    Private Sub SaveSession()
      Dim json = SessionStore.ToJson(BuildSession())
      If json = _lastSavedJson Then Return
      SessionStore.Save(json)
      _lastSavedJson = json
    End Sub

    Private Function ToLayoutX(windowX As Integer) As Integer
      Return CInt(Math.Floor((windowX * _eventScale - _viewX) / _scale))
    End Function

    Private Function ToLayoutY(windowY As Integer) As Integer
      Return CInt(Math.Floor((windowY * _eventScale - _viewY) / _scale))
    End Function

    Private Sub BuildLayout()
      _run = New RunButton(12, 32, 76, 34)

      _tempo = New Slider(152, 40, 110, RhythmModel.MinBpm, RhythmModel.MaxBpm, _model.Bpm)
      AddHandler _tempo.ValueChanged, Sub() _model.Bpm = _tempo.Value

      _volume = New Slider(418, 40, 110, 0, 100, _model.VolumePercent)
      AddHandler _volume.ValueChanged, Sub() _model.VolumePercent = _volume.Value

      ' pattern bar: the eight patterns, the preset list and shuffle
      For i = 0 To RhythmModel.PatternCount - 1
        _patterns.Add(New ToggleButton(GridX + i * PadGrid.PitchX, BarY, PadGrid.PadWidth, 24, CStr(i + 1), Accent))
      Next
      _patterns(_model.CurrentPattern).Checked = True
      _preset = New DropDown(410, BarY, 130, 24, RhythmModel.PresetNames, "Preset")
      _shuffle = New ToggleButton(556, BarY, 92, 24, "Shuffle", Accent)
      _shuffle.Checked = _model.ShuffleOn

      _grid = New PadGrid(GridX, GridY, _model.Mixer.Count, Steps)
      ' the first instrument goes at the bottom, next to the velocity lane (rows read bottom to top)
      For r = 0 To _model.Mixer.Count - 1
        _names.Add(_model.Mixer(TrackOf(r) + 1).Name)
        Dim top = _grid.RowTop(r)
        _mute.Add(New ToggleButton(96, top + 10, 20, 16, "M", MuteColor) With {.Checked = _model.IsMuted(TrackOf(r))})
        _solo.Add(New ToggleButton(120, top + 10, 20, 16, "S", SoloColor) With {.Checked = _model.IsSolo(TrackOf(r))})
      Next

      _selected = _grid.Rows - 1 ' the bottom row, the first instrument

      RefreshFromModel()

      ' the lane sits under the grid panel (which ends 6 px below the last row)
      _lane = New VelocityLane(GridX, GridY + _grid.Height + 18, LaneHeight, Steps)
    End Sub

    ''' <summary>Copies the steps and velocities of the current pattern from the mixer into the grid.</summary>
    Private Sub RefreshFromModel()
      For r = 0 To _grid.Rows - 1
        Dim t = _model.Mixer(TrackOf(r) + 1)
        For c = 0 To t.Length - 1
          _grid.Steps(r, c) = t(c + 1)
          _grid.Velocity(r, c) = t.Velocity(c + 1)
        Next
      Next
    End Sub

    Private Sub ChoosePattern(index As Integer)
      If index = _model.CurrentPattern Then Return
      _model.SelectPattern(index)
      For i = 0 To _patterns.Count - 1
        _patterns(i).Checked = (i = index)
      Next
      _preset.Caption = "Preset"
      RefreshFromModel()
    End Sub

    Private Function CurrentPatternHasSteps() As Boolean
      For r = 0 To _grid.Rows - 1
        For c = 0 To Steps - 1
          If _grid.Steps(r, c) Then Return True
        Next
      Next
      Return False
    End Function

    Public Sub Run()
      Dim ev As SDL.SDL_Event
      Do While _running
        Do While SDL.SDL_PollEvent(ev) <> 0
          Handle(ev)
        Loop
        Render()
        ' keep the saved session fresh, so a crash or a forced close loses little
        Dim now = SDL.SDL_GetTicks()
        If now - _lastSaveTick > 3000UI Then
          _lastSaveTick = now
          SaveSession()
        End If
      Loop
      SaveSession()
    End Sub

    Private Sub Handle(ev As SDL.SDL_Event)
      Select Case ev.type
        Case SDL.SDL_EventType.SDL_QUIT
          _running = False

        Case SDL.SDL_EventType.SDL_MOUSEMOTION
          MouseMoved(ToLayoutX(ev.motion.x), ToLayoutY(ev.motion.y))

        Case SDL.SDL_EventType.SDL_MOUSEBUTTONDOWN
          If ev.button.button = SDL.SDL_BUTTON_LEFT Then MouseDown(ToLayoutX(ev.button.x), ToLayoutY(ev.button.y))

        Case SDL.SDL_EventType.SDL_MOUSEBUTTONUP
          If ev.button.button = SDL.SDL_BUTTON_LEFT Then MouseUp(ToLayoutX(ev.button.x), ToLayoutY(ev.button.y))

        Case SDL.SDL_EventType.SDL_MOUSEWHEEL
          Dim mx, my As Integer
          SDL.SDL_GetMouseState(mx, my)
          MouseWheel(ToLayoutX(mx), ToLayoutY(my), ev.wheel.y)

        Case SDL.SDL_EventType.SDL_KEYDOWN
          If ev.key.repeat = 0 Then
            Dim key = ev.key.keysym.sym
            If key = SDL.SDL_Keycode.SDLK_SPACE Then
              ToggleRun()
            ElseIf key >= SDL.SDL_Keycode.SDLK_1 AndAlso key < SDL.SDL_Keycode.SDLK_1 + RhythmModel.PatternCount Then
              ChoosePattern(CInt(key - SDL.SDL_Keycode.SDLK_1)) ' keys 1 to 8 pick a pattern
            End If
          End If

        Case SDL.SDL_EventType.SDL_WINDOWEVENT
          Select Case ev.window.windowEvent
            Case SDL.SDL_WindowEventID.SDL_WINDOWEVENT_LEAVE
              ClearHover()
            Case SDL.SDL_WindowEventID.SDL_WINDOWEVENT_SIZE_CHANGED, SDL.SDL_WindowEventID.SDL_WINDOWEVENT_RESIZED,
                 SDL.SDL_WindowEventID.SDL_WINDOWEVENT_MAXIMIZED, SDL.SDL_WindowEventID.SDL_WINDOWEVENT_RESTORED,
                 SDL.SDL_WindowEventID.SDL_WINDOWEVENT_MOVED
              UpdateMetrics()
              RememberNormalRect()
          End Select
      End Select
    End Sub

    Private Sub ClearHover()
      _run.Hot = False
      _run.Pressed = False
      _tempo.Hot = False
      _volume.Hot = False
      _grid.HotRow = -1
      _grid.HotColumn = -1
      _lane.HotColumn = -1
      _preset.Hot = False
      _preset.HotItem = -1
      _shuffle.Hot = False
      For Each b In _patterns
        b.Hot = False
      Next
      For Each b In _mute
        b.Hot = False
      Next
      For Each b In _solo
        b.Hot = False
      Next
    End Sub

    Private Sub ToggleRun()
      _model.Toggle()
      _run.Running = _model.IsPlaying
    End Sub

    ''' <summary>The mixer track shown in a grid row (the grid is upside down: row 0 is the last track).</summary>
    Private Function TrackOf(row As Integer) As Integer
      Return _model.Mixer.Count - 1 - row
    End Function

    Private Sub SetStep(row As Integer, column As Integer, value As Boolean)
      If _grid.Steps(row, column) = value Then Return
      _grid.Steps(row, column) = value
      _model.Mixer(TrackOf(row) + 1)(column + 1) = value
    End Sub

    Private Sub SetVelocity(row As Integer, column As Integer, value As Integer)
      value = Math.Max(1, Math.Min(127, value))
      If _grid.Velocity(row, column) = value Then Return
      _grid.Velocity(row, column) = value
      _model.SetVelocity(TrackOf(row), column, value)
    End Sub

    ''' <summary>Drags the velocity of the selected row's step under the mouse (only for steps that are on).</summary>
    Private Sub EditLane(px As Integer, py As Integer)
      Dim c = _lane.ColumnAt(px)
      If c >= 0 AndAlso _grid.Steps(_selected, c) Then SetVelocity(_selected, c, _lane.VelocityAt(py))
    End Sub

    Private Sub MouseMoved(px As Integer, py As Integer)
      _menu.MouseMove(px, py)
      _preset.MouseMove(px, py)
      _shuffle.Hot = _shuffle.Contains(px, py)
      For Each b In _patterns
        b.Hot = b.Contains(px, py)
      Next
      _run.Hot = _run.Contains(px, py)
      _tempo.Hot = _tempo.Contains(px, py)
      _volume.Hot = _volume.Contains(px, py)
      For Each b In _mute
        b.Hot = b.Contains(px, py)
      Next
      For Each b In _solo
        b.Hot = b.Contains(px, py)
      Next

      Dim r, c As Integer
      If _grid.HitTest(px, py, r, c) Then
        _grid.HotRow = r
        _grid.HotColumn = c
        If _painting Then SetStep(r, c, _paintState) ' dragging across pads paints them
      Else
        _grid.HotRow = -1
        _grid.HotColumn = -1
      End If

      _lane.HotColumn = If(_lane.Contains(px, py), _lane.ColumnAt(px), -1)
      If _laneDragging Then EditLane(px, py)

      If _tempo.Dragging Then _tempo.SetFromMouse(px)
      If _volume.Dragging Then _volume.SetFromMouse(px)
    End Sub

    Private Sub MouseDown(px As Integer, py As Integer)
      ' an open preset list takes the click first: a choice loads that beat, anything else closes the list
      If _preset.IsOpen Then
        Dim item = _preset.ItemAt(px, py)
        _preset.IsOpen = False
        If item >= 0 Then
          _model.LoadPreset(item)
          RefreshFromModel()
          _preset.Caption = _preset.Items(item)
        End If
        Return
      End If

      Dim wasCaptured = _menu.Captures(px, py)
      If _menu.MouseDown(px, py) Then
        _running = False
        Return
      End If
      If wasCaptured Then Return

      If _run.Contains(px, py) Then
        _run.Pressed = True
        Return
      End If

      If _preset.ContainsBox(px, py) Then
        _preset.IsOpen = True
        Return
      End If
      If _shuffle.Contains(px, py) Then
        _shuffle.Checked = Not _shuffle.Checked
        _model.ShuffleOn = _shuffle.Checked
        Return
      End If
      For i = 0 To _patterns.Count - 1
        If _patterns(i).Contains(px, py) Then
          ChoosePattern(i)
          Return
        End If
      Next

      If _tempo.Contains(px, py) Then
        _tempo.Dragging = True
        _tempo.SetFromMouse(px)
        Return
      End If
      If _volume.Contains(px, py) Then
        _volume.Dragging = True
        _volume.SetFromMouse(px)
        Return
      End If

      If _lane.Contains(px, py) Then
        _laneDragging = True
        EditLane(px, py)
        Return
      End If

      For i = 0 To _mute.Count - 1
        If _mute(i).Contains(px, py) Then
          _mute(i).Checked = Not _mute(i).Checked
          _model.SetMuted(TrackOf(i), _mute(i).Checked)
          Return
        End If
        If _solo(i).Contains(px, py) Then
          _solo(i).Checked = Not _solo(i).Checked
          _model.SetSolo(TrackOf(i), _solo(i).Checked)
          Return
        End If
        ' the name picks which row the velocity lane edits
        If Inside(px, py, 4, _grid.RowTop(i), 90, PadGrid.PitchY) Then
          _selected = i
          Return
        End If
      Next

      Dim r, c As Integer
      If _grid.HitTest(px, py, r, c) Then
        _selected = r
        _paintState = Not _grid.Steps(r, c)
        _painting = True
        SetStep(r, c, _paintState)
      End If
    End Sub

    Private Sub MouseUp(px As Integer, py As Integer)
      _painting = False
      _laneDragging = False
      _tempo.Dragging = False
      _volume.Dragging = False
      If _run.Pressed Then
        _run.Pressed = False
        If _run.Contains(px, py) Then ToggleRun()
      End If
    End Sub

    Private Sub MouseWheel(px As Integer, py As Integer, delta As Integer)
      If _tempo.Contains(px, py) Then
        _tempo.Value += delta * 2
        Return
      End If
      If _volume.Contains(px, py) Then
        _volume.Value += delta * 5
        Return
      End If

      ' over a lit pad, or over a bar of the lane: change that step's velocity
      Dim r, c As Integer
      If _grid.HitTest(px, py, r, c) Then
        If _grid.Steps(r, c) Then SetVelocity(r, c, _grid.Velocity(r, c) + delta * WheelVelocityStep)
      ElseIf _lane.Contains(px, py) Then
        c = _lane.ColumnAt(px)
        If c >= 0 AndAlso _grid.Steps(_selected, c) Then SetVelocity(_selected, c, _grid.Velocity(_selected, c) + delta * WheelVelocityStep)
      End If
    End Sub

    Private Sub Render()
      ' the whole window first (the bars around the layout when the shape differs), then the scaled layout area
      SDL.SDL_RenderSetScale(_renderer, 1.0F, 1.0F)
      Dim full As New SDL.SDL_Rect With {.x = 0, .y = 0, .w = _outW, .h = _outH}
      SDL.SDL_RenderSetViewport(_renderer, full)
      Fill(_renderer, 0, 0, _outW, _outH, Background)
      Dim view As New SDL.SDL_Rect With {.x = _viewX, .y = _viewY, .w = CInt(ClientWidth * _scale), .h = CInt(ClientHeight * _scale)}
      SDL.SDL_RenderSetViewport(_renderer, view)
      SDL.SDL_RenderSetScale(_renderer, _scale, _scale)
      Fill(_renderer, 0, 0, ClientWidth, ClientHeight, Background)

      ' header: transport, tempo, volume
      _run.Draw(_renderer, _font)
      HeaderText("Tempo", 104)
      _tempo.Draw(_renderer)
      HeaderText(_tempo.Value & " BPM", 270)
      HeaderText("Volume", 366)
      _volume.Draw(_renderer)
      HeaderText(_volume.Value & "%", 536)

      ' pattern bar
      _font.Draw(_renderer, "Pattern", 14, BarY + (24 - _font.LineHeight) \ 2, TextBright.R, TextBright.G, TextBright.B)
      Dim anySteps = CurrentPatternHasSteps()
      For i = 0 To _patterns.Count - 1
        _patterns(i).Dot = If(i = _model.CurrentPattern, anySteps, Not _model.IsPatternEmpty(i))
        _patterns(i).Draw(_renderer, _font)
      Next
      _shuffle.Draw(_renderer, _font)
      _preset.Draw(_renderer, _font)

      ' the grid
      FillRound(_renderer, GridX - 6, GridY - 6, _grid.Width + 12, _grid.Height + 12, Panel)
      Dim current = If(_model.IsPlaying, _model.CurrentStep, -1)

      For c = 0 To Steps - 1
        Dim lit = (c = current)
        Dim label = CStr(c + 1)
        Dim cx = GridX + c * PadGrid.PitchX
        _font.Draw(_renderer, label, cx + (PadGrid.PitchX - _font.Measure(label)) \ 2, GridY - 24,
                   If(lit, Accent.R, TextDim.R), If(lit, Accent.G, TextDim.G), If(lit, Accent.B, TextDim.B))
      Next

      Dim audible(_grid.Rows - 1) As Boolean
      For r = 0 To _grid.Rows - 1
        audible(r) = _model.IsAudible(TrackOf(r))
      Next
      _grid.Draw(_renderer, current, audible)

      For r = 0 To _grid.Rows - 1
        Dim top = _grid.RowTop(r)
        Dim ink = If(audible(r), TextBright, TextDim)
        If r = _selected Then
          ' marker for the row the velocity lane is showing
          FillRound(_renderer, 6, top + 10, 3, 16, Accent)
        End If
        _font.Draw(_renderer, _names(r), 14, top + (PadGrid.PitchY - _font.LineHeight) \ 2, ink.R, ink.G, ink.B)
        _mute(r).Draw(_renderer, _font)
        _solo(r).Draw(_renderer, _font)
      Next

      ' the velocity lane for the selected row
      Dim laneSteps(Steps - 1) As Boolean
      Dim laneVelocity(Steps - 1) As Integer
      For c = 0 To Steps - 1
        laneSteps(c) = _grid.Steps(_selected, c)
        laneVelocity(c) = _grid.Velocity(_selected, c)
      Next
      _lane.Draw(_renderer, laneSteps, laneVelocity, current, audible(_selected))
      _font.Draw(_renderer, "Velocity", 14, _lane.Y + 6, TextBright.R, TextBright.G, TextBright.B)
      _font.Draw(_renderer, _names(_selected), 14, _lane.Y + 6 + _font.LineHeight, TextDim.R, TextDim.G, TextDim.B)
      If _lane.HotColumn >= 0 AndAlso laneSteps(_lane.HotColumn) Then
        _font.Draw(_renderer, CStr(laneVelocity(_lane.HotColumn)), 14, _lane.Y + HoverValueOffset(), Accent.R, Accent.G, Accent.B)
      End If

      _menu.Draw(_renderer, _font, ClientWidth)
      _menu.DrawDropDown(_renderer, _font)
      _preset.DrawList(_renderer, _font)

      SDL.SDL_RenderPresent(_renderer)
    End Sub

    ' vertical offset (inside the lane's label column) for the hovered value
    Private Function HoverValueOffset() As Integer
      Return 6 + 2 * _font.LineHeight + 4
    End Function

    Private Sub HeaderText(text As String, x As Integer)
      _font.Draw(_renderer, text, x, 49 - _font.LineHeight \ 2, TextBright.R, TextBright.G, TextBright.B)
    End Sub

    Public Sub Dispose() Implements IDisposable.Dispose
      If _model IsNot Nothing Then _model.Dispose() : _model = Nothing
      If _font IsNot Nothing Then _font.Dispose() : _font = Nothing
      If _renderer <> IntPtr.Zero Then SDL.SDL_DestroyRenderer(_renderer) : _renderer = IntPtr.Zero
      If _window <> IntPtr.Zero Then SDL.SDL_DestroyWindow(_window) : _window = IntPtr.Zero
    End Sub

  End Class

End Namespace
