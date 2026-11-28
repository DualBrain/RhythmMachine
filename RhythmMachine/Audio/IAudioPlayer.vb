Namespace RhythmMachine.Audio

  ''' <summary>
  ''' Delegate used to fill in a buffer
  ''' </summary>
  Public Delegate Sub PullAudioCallback(ByVal data As IntPtr, ByVal count As Integer)

  ''' <summary>
  ''' Audio player interface
  ''' </summary>
  Public Interface IAudioPlayer
    Inherits IDisposable
    ReadOnly Property SamplingRate() As Integer
    ReadOnly Property BitsPerSample() As Integer
    ReadOnly Property Channels() As Integer
    Function GetBufferedSize() As Integer
    ''' <summary>Bytes the device has played since Play (-1 if unknown).</summary>
    Function GetPlayedSize() As Long
    Sub Play(ByVal onAudioData As PullAudioCallback)
    Sub [Stop]()
  End Interface

End Namespace