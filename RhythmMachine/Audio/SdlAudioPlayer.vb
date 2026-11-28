Imports System.Runtime.InteropServices
Imports System.Threading
Imports SDL2

Namespace RhythmMachine.Audio

  ''' <summary>
  ''' Plays through SDL's audio device, which works the same on Windows, Linux and macOS.
  ''' A background thread keeps SDL's queue topped up to a small latency by asking the mixer for more audio.
  ''' </summary>
  Public Class SdlAudioPlayer
    Implements IAudioPlayer

    Private Const MaxLatencyMs As Integer = 120
    Private Const ChunkMs As Integer = 20
    Private Const DeviceSamples As UShort = 512

    Private ReadOnly _rate As Integer
    Private ReadOnly _bits As Integer
    Private ReadOnly _channels As Integer
    Private _device As UInteger
    Private _deviceBytes As Integer ' what SDL itself holds in its device buffer
    Private _pullAudio As PullAudioCallback
    Private _thread As Thread
    Private _playing As Boolean
    Private _bytesQueued As Long
    Private _chunk As IntPtr
    Private _chunkSize As Integer

    <DllImport("SDL2", EntryPoint:="SDL_OpenAudioDevice", CallingConvention:=CallingConvention.Cdecl)>
    Private Shared Function OpenDefaultDevice(device As IntPtr, isCapture As Integer,
                                              ByRef desired As SDL.SDL_AudioSpec, ByRef obtained As SDL.SDL_AudioSpec,
                                              allowedChanges As Integer) As UInteger
    End Function

    Public Sub New(sampleRate As Integer, bitsPerSample As Integer, channels As Integer)
      _rate = sampleRate
      _bits = bitsPerSample
      _channels = channels
      If SDL.SDL_WasInit(SDL.SDL_INIT_AUDIO) = 0 Then
        If SDL.SDL_InitSubSystem(SDL.SDL_INIT_AUDIO) <> 0 Then
          Throw New InvalidOperationException("SDL audio failed to start: " & SDL.SDL_GetError())
        End If
      End If
    End Sub

    Public ReadOnly Property SamplingRate As Integer Implements IAudioPlayer.SamplingRate
      Get
        Return _rate
      End Get
    End Property

    Public ReadOnly Property BitsPerSample As Integer Implements IAudioPlayer.BitsPerSample
      Get
        Return _bits
      End Get
    End Property

    Public ReadOnly Property Channels As Integer Implements IAudioPlayer.Channels
      Get
        Return _channels
      End Get
    End Property

    Private ReadOnly Property BytesPerSecond As Integer
      Get
        Return _rate * _channels * _bits \ 8
      End Get
    End Property

    Private ReadOnly Property BlockAlign As Integer
      Get
        Return _channels * _bits \ 8
      End Get
    End Property

    Public Sub Play(onAudioData As PullAudioCallback) Implements IAudioPlayer.Play
      [Stop]()
      _pullAudio = onAudioData

      Dim want As New SDL.SDL_AudioSpec With {
        .freq = _rate,
        .format = SDL.AUDIO_S16,
        .channels = CByte(_channels),
        .samples = DeviceSamples,
        .callback = Nothing ' no callback: audio is queued with SDL_QueueAudio
      }
      Dim have As New SDL.SDL_AudioSpec
      ' a null device name means "the system's current default output"; the SDL2-CS wrapper can't pass null, so call SDL directly
      _device = OpenDefaultDevice(IntPtr.Zero, 0, want, have, 0)
      If _device = 0UI Then Throw New InvalidOperationException("SDL_OpenAudioDevice failed: " & SDL.SDL_GetError())
      If have.freq <> _rate OrElse have.channels <> _channels Then
        SDL.SDL_CloseAudioDevice(_device)
        _device = 0UI
        Throw New InvalidOperationException("The audio device does not support " & _rate & " Hz, " & _channels & " channel(s).")
      End If
      _deviceBytes = have.samples * BlockAlign

      _chunkSize = BytesPerSecond * ChunkMs \ 1000
      _chunkSize -= _chunkSize Mod BlockAlign
      _chunk = Marshal.AllocHGlobal(_chunkSize)
      _bytesQueued = 0
      _playing = True
      _thread = New Thread(AddressOf Feed) With {.IsBackground = True, .Name = "audio"}
      _thread.Start()
      SDL.SDL_PauseAudioDevice(_device, 0)
    End Sub

    Private Sub Feed()
      Try
        Dim wanted = BytesPerSecond * MaxLatencyMs \ 1000
        Do While _playing
          Do While _playing AndAlso SDL.SDL_GetQueuedAudioSize(_device) + CUInt(_chunkSize) <= CUInt(wanted)
            _pullAudio(_chunk, _chunkSize)
            If SDL.SDL_QueueAudio(_device, _chunk, CUInt(_chunkSize)) <> 0 Then Exit Do
            Interlocked.Add(_bytesQueued, _chunkSize)
          Loop
          Thread.Sleep(3)
        Loop
      Catch ex As Exception
        _playing = False
      End Try
    End Sub

    Public Sub [Stop]() Implements IAudioPlayer.Stop
      _playing = False
      If _thread IsNot Nothing Then
        _thread.Join()
        _thread = Nothing
      End If
      If _device <> 0UI Then
        SDL.SDL_ClearQueuedAudio(_device)
        SDL.SDL_CloseAudioDevice(_device)
        _device = 0UI
      End If
      If _chunk <> IntPtr.Zero Then
        Marshal.FreeHGlobal(_chunk)
        _chunk = IntPtr.Zero
      End If
    End Sub

    ''' <summary>Bytes the device has finished playing since Play: what was queued, minus what is still waiting.</summary>
    Public Function GetPlayedSize() As Long Implements IAudioPlayer.GetPlayedSize
      Dim device = _device
      If device = 0UI Then Return -1
      Dim queued = Interlocked.Read(_bytesQueued)
      Dim waiting As Long = SDL.SDL_GetQueuedAudioSize(device)
      ' SDL moves data into its own device buffer in blocks, so part of "played" is still just ahead of the speaker
      Dim played = queued - waiting - _deviceBytes
      Return Math.Max(0L, played - (played Mod BlockAlign))
    End Function

    Public Function GetBufferedSize() As Integer Implements IAudioPlayer.GetBufferedSize
      Dim device = _device
      If device = 0UI Then Return 0
      Return CInt(SDL.SDL_GetQueuedAudioSize(device)) + _deviceBytes
    End Function

    Public Sub Dispose() Implements IDisposable.Dispose
      [Stop]()
    End Sub

  End Class

End Namespace
