Imports System.IO
Imports System.Runtime.InteropServices
Imports System.Threading

Namespace RhythmMachine.Audio

  Public Class WaveOutPlayer
    Implements IDisposable, RhythmMachine.Audio.IAudioPlayer

    Private Const MaxLatencyMs As Integer = 200
    Private Const BufferCount As Integer = 4

    Private _waveOut As RhythmMachine.Audio.WaveOut
    Private _buffers() As RhythmMachine.Audio.WaveOutBuffer
    Private _pullAudio As RhythmMachine.Audio.PullAudioCallback
    Private _isPlaying As Boolean = False
    Private _bufferBytes As Integer
    Private _format As RhythmMachine.Audio.WAVEFORMATEX
    Private _audioThread As Thread
    Private _bytesWritten As Long
    Private _clock As Stopwatch
    Private _lastRaw As Long
    Private _lastRawMs As Long
    Private _lastEst As Long
    Private ReadOnly _posLock As New Object

    Public Shared Function CreateWaveFormat(ByVal sr As Integer, ByVal bps As Short, ByVal ch As Short) As RhythmMachine.Audio.WAVEFORMATEX
      Dim wfx As New RhythmMachine.Audio.WAVEFORMATEX(sr, bps, ch)
      Return wfx
    End Function

    Public Sub New(ByVal owner As Object, ByVal sr As Integer, ByVal bps As Short, ByVal ch As Short)
      MyClass.New(owner, CreateWaveFormat(sr, bps, ch))
    End Sub

    Public Sub New(ByVal owner As Object, ByVal format As RhythmMachine.Audio.WAVEFORMATEX)
      _format = format
      _bufferBytes = CInt(format.nAvgBytesPerSec * (MaxLatencyMs \ BufferCount) / 1000)
      _waveOut = New RhythmMachine.Audio.WaveOut()
      AddHandler _waveOut.PlaybackStopped, AddressOf PlaybackStopped
    End Sub

    Private Sub PlaybackStopped(sender As Object, e As EventArgs)
      _isPlaying = False
    End Sub

    Protected Overloads Overrides Sub Finalize()
      Dispose()
      MyBase.Finalize()
    End Sub

    Public Sub Dispose() Implements IDisposable.Dispose
      [Stop]()
      If _waveOut IsNot Nothing Then
        RemoveHandler _waveOut.PlaybackStopped, AddressOf PlaybackStopped
        _waveOut.Dispose()
        _waveOut = Nothing
      End If
      GC.SuppressFinalize(Me)
    End Sub

    Public ReadOnly Property SamplingRate() As Integer Implements RhythmMachine.Audio.IAudioPlayer.SamplingRate
      Get
        Return _format.nSamplesPerSec
      End Get
    End Property

    Public ReadOnly Property BitsPerSample() As Integer Implements RhythmMachine.Audio.IAudioPlayer.BitsPerSample
      Get
        Return _format.wBitsPerSample
      End Get
    End Property

    Public ReadOnly Property Channels() As Integer Implements RhythmMachine.Audio.IAudioPlayer.Channels
      Get
        Return _format.nChannels
      End Get
    End Property

    Private Sub AudioLoop()
      Try
        Do While _isPlaying
          For Each b In _buffers
            If Not _isPlaying Then Exit For
            If Not b.IsQueued OrElse b.IsDone Then
              If b.IsPrepared Then b.Unprepare()
              If _pullAudio IsNot Nothing Then
                _pullAudio(b.BufferPtr, b.BufferSize)
              End If
              b.Prepare()
              _waveOut.WriteBuffer(b)
              _bytesWritten += b.BufferSize
            End If
          Next
          Thread.Sleep(5)
        Loop
      Catch ex As Exception
        _isPlaying = False
      End Try
    End Sub

    Public Sub Play(ByVal pullAudio As RhythmMachine.Audio.PullAudioCallback) Implements RhythmMachine.Audio.IAudioPlayer.Play
      [Stop]()

      If _waveOut.IsOpen Then _waveOut.Close()
      _pullAudio = pullAudio
      _waveOut.Init(_format)
      _bytesWritten = 0
      SyncLock _posLock
        _clock = Stopwatch.StartNew()
        _lastRaw = 0
        _lastRawMs = 0
        _lastEst = 0
      End SyncLock

      ' a small ring of buffers keeps the device fed
      Dim size As Integer = _bufferBytes - (_bufferBytes Mod _format.nBlockAlign)
      _buffers = New RhythmMachine.Audio.WaveOutBuffer(BufferCount - 1) {}
      For i As Integer = 0 To BufferCount - 1
        _buffers(i) = New RhythmMachine.Audio.WaveOutBuffer(_waveOut, size)
      Next

      _isPlaying = True
      _audioThread = New Thread(AddressOf AudioLoop)
      _audioThread.IsBackground = True
      _audioThread.Start()
    End Sub

    Public Sub [Stop]() Implements RhythmMachine.Audio.IAudioPlayer.Stop
      _isPlaying = False

      If _audioThread IsNot Nothing Then
        _audioThread.Join()
        _audioThread = Nothing
      End If

      If _waveOut IsNot Nothing AndAlso _waveOut.IsOpen Then
        _waveOut.Reset()
      End If

      If _buffers IsNot Nothing Then
        For Each b In _buffers
          b.Unprepare()
        Next
        _buffers = Nothing
      End If
    End Sub

    Public Function GetPlayedSize() As Long Implements RhythmMachine.Audio.IAudioPlayer.GetPlayedSize
      If _waveOut Is Nothing OrElse _clock Is Nothing Then Return -1
      Dim raw As Long = _waveOut.GetPositionBytes()
      If raw < 0 Then Return -1
      ' The driver reports its position in coarse, uneven steps. Smooth it: between changes of the
      ' reported value, advance by elapsed time, and never let the answer go backwards or past what was written.
      SyncLock _posLock
        Dim now As Long = _clock.ElapsedMilliseconds
        If raw <> _lastRaw Then
          _lastRaw = raw
          _lastRawMs = now
        End If
        Dim elapsed As Long = Math.Min(now - _lastRawMs, 60L)
        Dim est As Long = _lastRaw + elapsed * _format.nAvgBytesPerSec \ 1000
        est = est - (est Mod _format.nBlockAlign)
        If est < _lastEst Then est = _lastEst
        If est > _bytesWritten Then est = Math.Max(_lastEst, _bytesWritten)
        _lastEst = est
        Return est
      End SyncLock
    End Function

    Public Function GetBufferedSize() As Integer Implements RhythmMachine.Audio.IAudioPlayer.GetBufferedSize
      Dim bufs = _buffers
      If bufs Is Nothing Then Return 0
      ' exact: bytes handed to the device minus bytes it has played
      Dim played As Long = _waveOut.GetPositionBytes()
      If played >= 0 Then Return CInt(Math.Max(0L, _bytesWritten - played))
      Dim total As Integer = 0
      For Each b In bufs
        If b IsNot Nothing AndAlso b.IsQueued AndAlso Not b.IsDone Then total += b.BufferSize
      Next
      Return total
    End Function

  End Class

End Namespace