Imports SDL2

Namespace RhythmMachine

  ''' <summary>
  ''' The step grid: one row of pads per instrument, one column per step, with the playhead column lit.
  ''' </summary>
  Public Module Blend

    ''' <summary>Mixes two colours; t = 0 gives a, t = 1 gives b.</summary>
    Public Function Lerp(a As Rgb, b As Rgb, t As Double) As Rgb
      t = Math.Max(0.0, Math.Min(1.0, t))
      Return New Rgb(CInt(a.R + (CInt(b.R) - a.R) * t), CInt(a.G + (CInt(b.G) - a.G) * t), CInt(a.B + (CInt(b.B) - a.B) * t))
    End Function

    ''' <summary>The colour of a lit pad or bar: dim at the softest velocity, full lime at 127.</summary>
    Public Function VelocityColor(velocity As Integer) As Rgb
      Return Lerp(New Rgb(28, 50, 90), PadOn, (velocity - 1) / 126.0)
    End Function

  End Module

  Public Class PadGrid

    Public Const PadWidth As Integer = 26
    Public Const PadHeight As Integer = 28
    Public Const PitchX As Integer = 30
    Public Const PitchY As Integer = 36

    Public ReadOnly X As Integer
    Public ReadOnly Y As Integer
    Public ReadOnly Rows As Integer
    Public ReadOnly Columns As Integer
    Public ReadOnly Steps(,) As Boolean
    Public ReadOnly Velocity(,) As Integer
    Public HotRow As Integer = -1
    Public HotColumn As Integer = -1

    Public Sub New(x As Integer, y As Integer, rows As Integer, columns As Integer)
      Me.X = x
      Me.Y = y
      Me.Rows = rows
      Me.Columns = columns
      Steps = New Boolean(rows - 1, columns - 1) {}
      Velocity = New Integer(rows - 1, columns - 1) {}
    End Sub

    Public ReadOnly Property Width As Integer
      Get
        Return Columns * PitchX
      End Get
    End Property

    Public ReadOnly Property Height As Integer
      Get
        Return Rows * PitchY
      End Get
    End Property

    Public ReadOnly Property RowTop(row As Integer) As Integer
      Get
        Return Y + row * PitchY
      End Get
    End Property

    ''' <summary>Finds the pad under a point; returns False when the point is not on a pad.</summary>
    Public Function HitTest(px As Integer, py As Integer, ByRef row As Integer, ByRef column As Integer) As Boolean
      If Not Inside(px, py, X, Y, Width, Height) Then Return False
      Dim c = (px - X) \ PitchX
      Dim r = (py - Y) \ PitchY
      Dim cx = X + c * PitchX + (PitchX - PadWidth) \ 2
      Dim cy = Y + r * PitchY + (PitchY - PadHeight) \ 2
      If Not Inside(px, py, cx, cy, PadWidth, PadHeight) Then Return False
      row = r
      column = c
      Return True
    End Function

    ''' <param name="playColumn">The column being heard, or -1.</param>
    ''' <param name="audible">Whether each row can be heard (muted or un-soloed rows are drawn dim).</param>
    Public Sub Draw(renderer As IntPtr, playColumn As Integer, audible() As Boolean)
      ' playhead stripe behind the whole column
      If playColumn >= 0 Then
        Fill(renderer, X + playColumn * PitchX, Y, PitchX, Height, Playhead)
      End If

      For r = 0 To Rows - 1
        For c = 0 To Columns - 1
          Dim px = X + c * PitchX + (PitchX - PadWidth) \ 2
          Dim py = Y + r * PitchY + (PitchY - PadHeight) \ 2
          Dim isHead = (c = playColumn)
          Dim isOn = Steps(r, c)

          Dim face As Rgb
          If isOn Then
            face = VelocityColor(Velocity(r, c))
            If Not audible(r) Then face = Lerp(PadOff, face, 0.45)
            If isHead AndAlso audible(r) Then face = Lerp(face, New Rgb(190, 224, 255), 0.55)
          ElseIf r = HotRow AndAlso c = HotColumn Then
            face = PadHover
          Else
            face = If((c \ 4) Mod 2 = 0, PadOffAlt, PadOff)
            If isHead Then face = face.Shade(14)
          End If

          FillRound(renderer, px, py, PadWidth, PadHeight, face)
          If isOn Then
            ' a lighter top edge gives the lit pads some depth
            Fill(renderer, px + 1, py, PadWidth - 2, 1, face.Shade(40))
            Fill(renderer, px + 1, py + PadHeight - 1, PadWidth - 2, 1, face.Shade(-40))
          End If
        Next
      Next
    End Sub

  End Class

  ''' <summary>
  ''' The velocity lane: one vertical bar per step for the selected row, drawn under the pad grid.
  ''' </summary>
  Public Class VelocityLane

    Public ReadOnly X As Integer
    Public ReadOnly Y As Integer
    Public ReadOnly Height As Integer
    Public ReadOnly Columns As Integer
    Public HotColumn As Integer = -1

    Public Sub New(x As Integer, y As Integer, height As Integer, columns As Integer)
      Me.X = x
      Me.Y = y
      Me.Height = height
      Me.Columns = columns
    End Sub

    Public ReadOnly Property Width As Integer
      Get
        Return Columns * PadGrid.PitchX
      End Get
    End Property

    ''' <summary>The column under a horizontal position, or -1.</summary>
    Public Function ColumnAt(px As Integer) As Integer
      If px < X OrElse px >= X + Width Then Return -1
      Return (px - X) \ PadGrid.PitchX
    End Function

    Public Function Contains(px As Integer, py As Integer) As Boolean
      Return Inside(px, py, X, Y - 4, Width, Height + 8)
    End Function

    ''' <summary>Velocity for a vertical position: the top of the lane is 127, the bottom is 1.</summary>
    Public Function VelocityAt(py As Integer) As Integer
      Dim t = (Y + Height - 1 - py) / CDbl(Height - 1)
      Return Math.Max(1, Math.Min(127, 1 + CInt(Math.Round(Math.Max(0.0, Math.Min(1.0, t)) * 126))))
    End Function

    Public Sub Draw(renderer As IntPtr, steps() As Boolean, velocity() As Integer, playColumn As Integer, audible As Boolean)
      FillRound(renderer, X - 6, Y - 6, Width + 12, Height + 12, Panel)
      If playColumn >= 0 Then
        Fill(renderer, X + playColumn * PadGrid.PitchX, Y - 6, PadGrid.PitchX, Height + 12, Playhead)
      End If

      For c = 0 To Columns - 1
        Dim bx = X + c * PadGrid.PitchX + (PadGrid.PitchX - PadGrid.PadWidth) \ 2
        ' every slot gets a faint track so the lane reads as a grid
        Fill(renderer, bx, Y, PadGrid.PadWidth, Height, If((c \ 4) Mod 2 = 0, New Rgb(46, 48, 53), New Rgb(42, 43, 48)))
        If steps(c) Then
          Dim h = Math.Max(2, CInt(Math.Round(velocity(c) / 127.0 * Height)))
          Dim face = VelocityColor(velocity(c))
          If Not audible Then face = Lerp(PadOff, face, 0.45)
          If c = HotColumn Then face = Lerp(face, New Rgb(190, 224, 255), 0.3)
          Fill(renderer, bx, Y + Height - h, PadGrid.PadWidth, h, face)
          Fill(renderer, bx, Y + Height - h, PadGrid.PadWidth, 1, face.Shade(40))
        Else
          Fill(renderer, bx, Y + Height - 2, PadGrid.PadWidth, 2, PadOff) ' an empty step has no bar
        End If
      Next
    End Sub

  End Class

  ''' <summary>A small latching button such as Mute or Solo.</summary>
  Public Class ToggleButton

    Public ReadOnly X As Integer
    Public ReadOnly Y As Integer
    Public ReadOnly Width As Integer
    Public ReadOnly Height As Integer
    Public ReadOnly Caption As String
    Public ReadOnly LitColor As Rgb
    Public Checked As Boolean
    Public Hot As Boolean
    ''' <summary>Shows a small dot under the caption (used to mark patterns that contain steps).</summary>
    Public Dot As Boolean

    Public Sub New(x As Integer, y As Integer, width As Integer, height As Integer, caption As String, litColor As Rgb)
      Me.X = x
      Me.Y = y
      Me.Width = width
      Me.Height = height
      Me.Caption = caption
      Me.LitColor = litColor
    End Sub

    Public Function Contains(px As Integer, py As Integer) As Boolean
      Return Inside(px, py, X, Y, Width, Height)
    End Function

    Public Sub Draw(renderer As IntPtr, font As BitmapFont)
      Dim face = If(Checked, LitColor, If(Hot, New Rgb(84, 87, 96), New Rgb(60, 62, 69)))
      FillRound(renderer, X, Y, Width, Height, face)
      DrawCentered(renderer, font, Caption, X, Y - If(Dot, 2, 0), Width, Height, If(Checked, New Rgb(24, 24, 26), TextBright))
      If Dot Then Fill(renderer, X + Width \ 2 - 2, Y + Height - 5, 4, 2, If(Checked, New Rgb(24, 24, 26), Accent))
    End Sub

  End Class

  ''' <summary>A drop-down list: a closed box showing a caption, and a list that opens under it.</summary>
  Public Class DropDown

    Public Const ItemHeight As Integer = 22

    Public ReadOnly X As Integer
    Public ReadOnly Y As Integer
    Public ReadOnly Width As Integer
    Public ReadOnly Height As Integer
    Public ReadOnly Items As String()
    Public Caption As String
    Public IsOpen As Boolean
    Public Hot As Boolean
    Public HotItem As Integer = -1

    Public Sub New(x As Integer, y As Integer, width As Integer, height As Integer, items As String(), caption As String)
      Me.X = x
      Me.Y = y
      Me.Width = width
      Me.Height = height
      Me.Items = items
      Me.Caption = caption
    End Sub

    Public Function ContainsBox(px As Integer, py As Integer) As Boolean
      Return Inside(px, py, X, Y, Width, Height)
    End Function

    ''' <summary>The list item under a point, or -1.</summary>
    Public Function ItemAt(px As Integer, py As Integer) As Integer
      If Not IsOpen OrElse Not Inside(px, py, X, Y + Height, Width, Items.Length * ItemHeight) Then Return -1
      Return (py - Y - Height) \ ItemHeight
    End Function

    Public Sub MouseMove(px As Integer, py As Integer)
      Hot = ContainsBox(px, py)
      HotItem = ItemAt(px, py)
    End Sub

    Public Sub Draw(renderer As IntPtr, font As BitmapFont)
      FillRound(renderer, X, Y, Width, Height, If(Hot OrElse IsOpen, New Rgb(72, 75, 84), New Rgb(60, 62, 69)))
      font.Draw(renderer, Caption, X + 10, Y + (Height - font.LineHeight) \ 2, TextBright.R, TextBright.G, TextBright.B)
      ' a small down arrow
      Dim ax = X + Width - 16
      Dim ay = Y + Height \ 2 - 2
      For i = 0 To 3
        Fill(renderer, ax + i, ay + i, 9 - 2 * i, 1, TextDim)
      Next
    End Sub

    ''' <summary>Drawn last so it sits over the rest of the window.</summary>
    Public Sub DrawList(renderer As IntPtr, font As BitmapFont)
      If Not IsOpen Then Return
      Dim top = Y + Height
      Fill(renderer, X, top, Width, Items.Length * ItemHeight, New Rgb(44, 45, 50))
      Outline(renderer, X, top, Width, Items.Length * ItemHeight, Edge)
      For i = 0 To Items.Length - 1
        If i = HotItem Then Fill(renderer, X + 1, top + i * ItemHeight, Width - 2, ItemHeight, New Rgb(70, 73, 82))
        font.Draw(renderer, Items(i), X + 10, top + i * ItemHeight + (ItemHeight - font.LineHeight) \ 2, TextBright.R, TextBright.G, TextBright.B)
      Next
    End Sub

  End Class

  ''' <summary>The big RUN button: a play triangle that turns into a stop square while running.</summary>
  Public Class RunButton

    Public ReadOnly X As Integer
    Public ReadOnly Y As Integer
    Public ReadOnly Width As Integer
    Public ReadOnly Height As Integer
    Public Running As Boolean
    Public Hot As Boolean
    Public Pressed As Boolean

    Public Sub New(x As Integer, y As Integer, width As Integer, height As Integer)
      Me.X = x
      Me.Y = y
      Me.Width = width
      Me.Height = height
    End Sub

    Public Function Contains(px As Integer, py As Integer) As Boolean
      Return Inside(px, py, X, Y, Width, Height)
    End Function

    Public Sub Draw(renderer As IntPtr, font As BitmapFont)
      Dim face As Rgb
      If Running Then
        face = If(Pressed, New Rgb(0, 96, 204), If(Hot, New Rgb(64, 160, 255), PadOn))
      Else
        face = If(Pressed, New Rgb(48, 50, 56), If(Hot, New Rgb(84, 87, 96), New Rgb(64, 66, 73)))
      End If
      FillRound(renderer, X, Y, Width, Height, face)
      Dim ink = If(Running, New Rgb(6, 20, 44), If(Hot, TextBright, New Rgb(190, 194, 200)))

      ' icon on the left
      Dim ix = X + 12
      Dim iy = Y + Height \ 2
      If Running Then
        Fill(renderer, ix, iy - 7, 14, 14, ink)
      Else
        For col = 0 To 12
          Dim half = (13 - col) * 7 \ 13
          Fill(renderer, ix + col, iy - half, 1, half * 2 + 1, ink)
        Next
      End If

      Dim caption = If(Running, "STOP", "RUN")
      font.Draw(renderer, caption, X + 34, Y + (Height - font.LineHeight) \ 2, ink.R, ink.G, ink.B)
    End Sub

  End Class

  ''' <summary>A horizontal slider with an integer range.</summary>
  Public Class Slider

    Private Const ThumbW As Integer = 10
    Private Const ThumbH As Integer = 18

    Public ReadOnly X As Integer
    Public ReadOnly Y As Integer
    Public ReadOnly Width As Integer
    Public ReadOnly Minimum As Integer
    Public ReadOnly Maximum As Integer
    Public Dragging As Boolean
    Public Hot As Boolean
    Private _value As Integer

    Public Event ValueChanged As EventHandler

    Public Sub New(x As Integer, y As Integer, width As Integer, minimum As Integer, maximum As Integer, value As Integer)
      Me.X = x
      Me.Y = y
      Me.Width = width
      Me.Minimum = minimum
      Me.Maximum = maximum
      _value = Math.Max(minimum, Math.Min(maximum, value))
    End Sub

    Public Property Value As Integer
      Get
        Return _value
      End Get
      Set(v As Integer)
        v = Math.Max(Minimum, Math.Min(Maximum, v))
        If v <> _value Then
          _value = v
          RaiseEvent ValueChanged(Me, EventArgs.Empty)
        End If
      End Set
    End Property

    Public Function Contains(px As Integer, py As Integer) As Boolean
      Return Inside(px, py, X, Y, Width, ThumbH)
    End Function

    ''' <summary>Moves the thumb to where the mouse is.</summary>
    Public Sub SetFromMouse(px As Integer)
      Dim span = Width - ThumbW
      Dim t = (px - X - ThumbW \ 2) / span
      Value = Minimum + CInt(Math.Round(Math.Max(0.0, Math.Min(1.0, t)) * (Maximum - Minimum)))
    End Sub

    Public Sub Draw(renderer As IntPtr)
      Dim span = Width - ThumbW
      Dim tx = X + CInt(Math.Round((_value - Minimum) / (Maximum - Minimum) * span))
      Dim gy = Y + ThumbH \ 2 - 2
      Fill(renderer, X, gy, Width, 4, New Rgb(72, 74, 82))
      Fill(renderer, X, gy, tx - X + ThumbW \ 2, 4, Accent)
      Dim face = If(Dragging, New Rgb(255, 255, 255), If(Hot, New Rgb(240, 242, 246), New Rgb(210, 214, 220)))
      FillRound(renderer, tx, Y, ThumbW, ThumbH, face)
    End Sub

  End Class

End Namespace
