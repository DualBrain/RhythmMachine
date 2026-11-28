Imports RhythmMachine.Audio
Imports RhythmMachine.Engine

Namespace RhythmMachine

  ''' <summary>
  ''' The drum machine without any UI: tracks, patterns and the mixer.
  ''' </summary>
  Public Class RhythmModel
    Implements IDisposable

    Public Const TrackLength As Integer = 16

    Public ReadOnly Mixer As Mixer
    Private _playing As Boolean

    Public Sub New()
      Dim player As IAudioPlayer = CreatePlayer()
      Dim resType As Type = GetType(RhythmModel)

      Mixer = New Mixer(player, 2)
      Mixer.Add(New Track("Bass drum", New Patch(resType, "bass.wav"), TrackLength))
      Mixer.Add(New Track("Snare drum", New Patch(resType, "snare.wav"), TrackLength))
      Mixer.Add(New Track("Closed hat", New Patch(resType, "closed.wav"), TrackLength))
      Mixer.Add(New Track("Open hat", New Patch(resType, "open.wav"), TrackLength))
      Mixer.Add(New Track("Toc", New Patch(resType, "rim.wav"), TrackLength))

      LoadPreset(0)
    End Sub

    ''' <summary>
    ''' The audio output: the Windows waveOut player there (it is the one tuned for tight tracking), SDL's audio everywhere else.
    ''' The environment variable RHYTHM_AUDIO (sdl or waveout) overrides the choice.
    ''' </summary>
    Private Shared Function CreatePlayer() As IAudioPlayer
      Dim choice = If(Environment.GetEnvironmentVariable("RHYTHM_AUDIO"), "").ToLowerInvariant()
      If choice = "" Then choice = If(OperatingSystem.IsWindows(), "waveout", "sdl")
      If choice = "sdl" Then Return New SdlAudioPlayer(22050, 16, 1)
      Return New WaveOutPlayer(Nothing, 22050, 16, 1)
    End Function

    Public ReadOnly Property IsPlaying As Boolean
      Get
        Return _playing
      End Get
    End Property

    Public Sub Toggle()
      If _playing Then
        Mixer.Stop()
        _playing = False
      Else
        Mixer.Play()
        _playing = True
      End If
    End Sub

    ''' <summary>One saved pattern: which steps are on, and how hard each is hit.</summary>
    Private Class PatternData
      Public ReadOnly Steps(,) As Boolean
      Public ReadOnly Velocity(,) As Integer

      Public Sub New(tracks As Integer, length As Integer)
        Steps = New Boolean(tracks - 1, length - 1) {}
        Velocity = New Integer(tracks - 1, length - 1) {}
        For t = 0 To tracks - 1
          For c = 0 To length - 1
            Velocity(t, c) = Track.MaxVelocity
          Next
        Next
      End Sub
    End Class

    Public Const PatternCount As Integer = 8

    ''' <summary>
    ''' The eight patterns. The mixer's tracks hold the current one; the others wait here, and the
    ''' current one is saved back when you switch away from it.
    ''' </summary>
    Private ReadOnly _bank(PatternCount - 1) As PatternData
    Private _currentPattern As Integer

    Public ReadOnly Property CurrentPattern As Integer
      Get
        Return _currentPattern
      End Get
    End Property

    Public Sub SelectPattern(index As Integer)
      If index < 0 OrElse index >= PatternCount OrElse index = _currentPattern Then Return
      _bank(_currentPattern) = Capture()
      Apply(If(_bank(index), New PatternData(Mixer.Count, TrackLength))) ' a pattern never used yet is empty
      _currentPattern = index
    End Sub

    Public Function IsPatternEmpty(index As Integer) As Boolean
      Dim data = If(index = _currentPattern, Capture(), _bank(index))
      If data Is Nothing Then Return True
      For t = 0 To data.Steps.GetLength(0) - 1
        For c = 0 To data.Steps.GetLength(1) - 1
          If data.Steps(t, c) Then Return False
        Next
      Next
      Return True
    End Function

    Private Function Capture() As PatternData
      Dim data As New PatternData(Mixer.Count, TrackLength)
      For t = 0 To Mixer.Count - 1
        For c = 0 To TrackLength - 1
          data.Steps(t, c) = Mixer(t + 1)(c + 1)
          data.Velocity(t, c) = Mixer(t + 1).Velocity(c + 1)
        Next
      Next
      Return data
    End Function

    Private Sub Apply(data As PatternData)
      For t = 0 To Mixer.Count - 1
        For c = 0 To TrackLength - 1
          Mixer(t + 1).Velocity(c + 1) = data.Velocity(t, c)
          Mixer(t + 1)(c + 1) = data.Steps(t, c)
        Next
      Next
    End Sub

    ''' <summary>A ready-made beat: one row of 16 steps per instrument (0 = empty, otherwise the velocity).</summary>
    Private Structure Preset
      Public ReadOnly Name As String
      Public ReadOnly Tracks As Byte()()

      Public Sub New(name As String, ParamArray tracks As Byte()())
        Me.Name = name
        Me.Tracks = tracks
      End Sub
    End Structure

    ' track order: bass drum, snare drum, closed hat, open hat, toc
    Private Shared ReadOnly s_presets As Preset() = {
      New Preset("Basic",
        New Byte() {127, 0, 0, 96, 112, 0, 0, 0, 127, 0, 0, 96, 112, 0, 0, 0},
        New Byte() {0, 0, 127, 0, 0, 0, 100, 0, 0, 0, 127, 0, 0, 0, 100, 0},
        New Byte() {127, 64, 0, 90, 127, 64, 0, 0, 127, 64, 0, 90, 127, 64, 0, 0},
        New Byte() {0, 0, 0, 0, 0, 0, 0, 110, 0, 0, 0, 0, 0, 0, 0, 80},
        New Byte() {0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0}),
      New Preset("Rock",
        New Byte() {127, 0, 0, 0, 110, 0, 0, 100, 127, 0, 0, 0, 110, 0, 0, 0},
        New Byte() {0, 0, 120, 0, 0, 0, 120, 0, 0, 0, 120, 0, 0, 0, 120, 0},
        New Byte() {110, 80, 100, 80, 110, 80, 100, 80, 110, 80, 100, 80, 110, 80, 100, 80},
        New Byte() {0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 110},
        New Byte() {0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0}),
      New Preset("House",
        New Byte() {127, 0, 127, 0, 127, 0, 127, 0, 127, 0, 127, 0, 127, 0, 127, 0},
        New Byte() {0, 0, 110, 0, 0, 0, 110, 0, 0, 0, 110, 0, 0, 0, 110, 0},
        New Byte() {0, 90, 0, 90, 0, 90, 0, 90, 0, 90, 0, 90, 0, 90, 0, 90},
        New Byte() {0, 0, 0, 0, 0, 0, 0, 100, 0, 0, 0, 0, 0, 0, 0, 100},
        New Byte() {0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0}),
      New Preset("Hip-hop",
        New Byte() {127, 0, 0, 100, 0, 0, 0, 0, 127, 0, 100, 0, 0, 0, 0, 0},
        New Byte() {0, 0, 127, 0, 0, 0, 127, 0, 0, 0, 127, 0, 0, 0, 127, 70},
        New Byte() {90, 0, 70, 0, 90, 0, 70, 0, 90, 0, 70, 0, 90, 0, 70, 0},
        New Byte() {0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0},
        New Byte() {0, 0, 0, 0, 0, 80, 0, 0, 0, 0, 0, 0, 0, 80, 0, 0}),
      New Preset("Funk",
        New Byte() {127, 0, 0, 90, 0, 0, 110, 0, 127, 0, 0, 0, 110, 0, 0, 90},
        New Byte() {0, 0, 127, 0, 0, 70, 0, 70, 0, 0, 127, 0, 0, 0, 127, 0},
        New Byte() {120, 60, 90, 60, 120, 60, 90, 60, 120, 60, 90, 60, 120, 60, 90, 60},
        New Byte() {0, 0, 0, 0, 0, 0, 0, 100, 0, 0, 0, 0, 0, 0, 0, 100},
        New Byte() {0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 80, 0, 0}),
      New Preset("Clear",
        New Byte() {0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0},
        New Byte() {0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0},
        New Byte() {0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0},
        New Byte() {0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0},
        New Byte() {0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0})}

    Public Shared ReadOnly Property PresetNames As String()
      Get
        Return s_presets.Select(Function(p) p.Name).ToArray()
      End Get
    End Property

    ''' <summary>Replaces the current pattern with a built-in beat.</summary>
    Public Sub LoadPreset(index As Integer)
      Dim preset = s_presets(index)
      For t = 0 To Mixer.Count - 1
        Dim track = Mixer(t + 1)
        For c = 1 To TrackLength
          track.Velocity(c) = Track.MaxVelocity ' a preset value of 1 means full velocity
        Next
        track.Init(preset.Tracks(t))
      Next
    End Sub

    ''' <summary>Swing on or off (every second step is played a little late).</summary>
    Public Property ShuffleOn As Boolean
      Get
        Return Mixer.Shuffle > 0
      End Get
      Set(value As Boolean)
        Mixer.Shuffle = If(value, 0.3F, 0.0F)
      End Set
    End Property

    Private ReadOnly _muted(4) As Boolean
    Private ReadOnly _solo(4) As Boolean

    Public Function IsMuted(track As Integer) As Boolean
      Return _muted(track)
    End Function

    Public Function IsSolo(track As Integer) As Boolean
      Return _solo(track)
    End Function

    Public Sub SetMuted(track As Integer, value As Boolean)
      _muted(track) = value
      ApplyAudibility()
    End Sub

    Public Sub SetSolo(track As Integer, value As Boolean)
      _solo(track) = value
      ApplyAudibility()
    End Sub

    ''' <summary>True when the track can be heard: not muted, and (if any track is soloed) soloed itself.</summary>
    Public Function IsAudible(track As Integer) As Boolean
      Dim anySolo = _solo.Any(Function(b) b)
      Return Not _muted(track) AndAlso (Not anySolo OrElse _solo(track))
    End Function

    Private Sub ApplyAudibility()
      For i = 0 To Mixer.Count - 1
        Mixer(i + 1).Enabled = IsAudible(i)
      Next
    End Sub

    ''' <summary>Step velocity of a track (0-based row and step), 1 to 127.</summary>
    Public Function GetVelocity(track As Integer, [step] As Integer) As Integer
      Return Mixer(track + 1).Velocity([step] + 1)
    End Function

    Public Sub SetVelocity(track As Integer, [step] As Integer, value As Integer)
      Mixer(track + 1).Velocity([step] + 1) = value
    End Sub

    ''' <summary>Everything worth remembering: all eight patterns, tempo, volume, shuffle, mute and solo.</summary>
    Public Function ExportSession() As SessionData
      Dim data As New SessionData With {.Bpm = Bpm, .Volume = VolumePercent, .Shuffle = ShuffleOn, .CurrentPattern = _currentPattern}
      For t = 0 To Mixer.Count - 1
        data.Muted.Add(_muted(t))
        data.Solo.Add(_solo(t))
      Next
      For i = 0 To PatternCount - 1
        Dim pd = If(i = _currentPattern, Capture(), _bank(i))
        If pd Is Nothing Then pd = New PatternData(Mixer.Count, TrackLength)
        Dim ps As New PatternState
        For t = 0 To Mixer.Count - 1
          Dim ts As New TrackState
          Dim chars(TrackLength - 1) As Char
          For c = 0 To TrackLength - 1
            chars(c) = If(pd.Steps(t, c), "1"c, "0"c)
            ts.Velocity.Add(pd.Velocity(t, c))
          Next
          ts.Steps = New String(chars)
          ps.Tracks.Add(ts)
        Next
        data.Patterns.Add(ps)
      Next
      Return data
    End Function

    ''' <summary>Restores what ExportSession saved. Anything missing or malformed is left as it is.</summary>
    Public Sub ImportSession(data As SessionData)
      If data Is Nothing Then Return
      Bpm = data.Bpm
      VolumePercent = data.Volume
      ShuffleOn = data.Shuffle

      For i = 0 To Math.Min(PatternCount, data.Patterns.Count) - 1
        Dim pd = ReadPattern(data.Patterns(i))
        If pd IsNot Nothing Then _bank(i) = pd
      Next

      Dim current = Math.Max(0, Math.Min(PatternCount - 1, data.CurrentPattern))
      Apply(If(_bank(current), New PatternData(Mixer.Count, TrackLength)))
      _currentPattern = current

      For t = 0 To Mixer.Count - 1
        _muted(t) = t < data.Muted.Count AndAlso data.Muted(t)
        _solo(t) = t < data.Solo.Count AndAlso data.Solo(t)
      Next
      ApplyAudibility()
    End Sub

    Private Function ReadPattern(ps As PatternState) As PatternData
      If ps Is Nothing OrElse ps.Tracks.Count <> Mixer.Count Then Return Nothing
      Dim pd As New PatternData(Mixer.Count, TrackLength)
      For t = 0 To Mixer.Count - 1
        Dim ts = ps.Tracks(t)
        If ts Is Nothing OrElse ts.Steps Is Nothing OrElse ts.Steps.Length <> TrackLength OrElse ts.Velocity.Count <> TrackLength Then Return Nothing
        For c = 0 To TrackLength - 1
          pd.Steps(t, c) = (ts.Steps(c) = "1"c)
          pd.Velocity(t, c) = Math.Max(1, Math.Min(Track.MaxVelocity, ts.Velocity(c)))
        Next
      Next
      Return pd
    End Function

    Public Const MinBpm As Integer = 40
    Public Const MaxBpm As Integer = 240

    Public Property Bpm As Integer
      Get
        Return Mixer.BPM
      End Get
      Set(value As Integer)
        Mixer.BPM = Math.Max(MinBpm, Math.Min(MaxBpm, value))
      End Set
    End Property

    ''' <summary>Master volume in percent (0 to 100); the gain follows a squared curve.</summary>
    Public Property VolumePercent As Integer
      Get
        Return CInt(Math.Round(Math.Sqrt(Mixer.Volume) * 100))
      End Get
      Set(value As Integer)
        Dim v = Math.Max(0, Math.Min(100, value)) / 100.0F
        Mixer.Volume = v * v
      End Set
    End Property

    ''' <summary>0-based step being heard right now.</summary>
    Public ReadOnly Property CurrentStep As Integer
      Get
        Return Mixer.CurrentTick Mod TrackLength
      End Get
    End Property

    Public Sub Dispose() Implements IDisposable.Dispose
      Mixer.Dispose()
    End Sub

  End Class

End Namespace
