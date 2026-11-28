Imports System.Runtime.InteropServices


Namespace RhythmMachine.Audio

  Public Enum WaveFormats
    Pcm = 1
    Float = 3
  End Enum

  Public Enum MMRESULT As UInteger
    MMSYSERR_NOERROR = 0
    MMSYSERR_ERROR = 1
    MMSYSERR_BADDEVICEID = 2
    MMSYSERR_NOTENABLED = 3
    MMSYSERR_ALLOCATED = 4
    MMSYSERR_INVALHANDLE = 5
    MMSYSERR_NODRIVER = 6
    MMSYSERR_NOMEM = 7
    MMSYSERR_NOTSUPPORTED = 8
    MMSYSERR_ERRVAL = 9
    MMSYSERR_HANDLEBUSY = 12
  End Enum

  <StructLayout(LayoutKind.Sequential)>
  Public Structure WAVEFORMATEX
    Public wFormatTag As Short
    Public nChannels As Short
    Public nSamplesPerSec As Integer
    Public nAvgBytesPerSec As Integer
    Public nBlockAlign As Short
    Public wBitsPerSample As Short
    Public cbSize As Short
    Public Sub New(rate As Integer, bits As Integer, channels As Integer)
      wFormatTag = CShort(WaveFormats.Pcm)
      nChannels = CShort(channels)
      nSamplesPerSec = rate
      wBitsPerSample = CShort(bits)
      cbSize = 0
      nBlockAlign = CShort(channels * (bits \ 8))
      nAvgBytesPerSec = nSamplesPerSec * nBlockAlign
    End Sub
  End Structure

  '<StructLayout(LayoutKind.Sequential)> _
  'Public Class WaveFormat
  '  Public wFormatTag As Short
  '  Public nChannels As Short
  '  Public nSamplesPerSec As Integer
  '  Public nAvgBytesPerSec As Integer
  '  Public nBlockAlign As Short
  '  Public wBitsPerSample As Short
  '  Public cbSize As Short

  '  Public ReadOnly Property AverageBytesPerSecond() As Integer
  '    Get
  '      Return nAvgBytesPerSec
  '    End Get
  '  End Property

  '  Public Sub New()
  '  End Sub

  '  Public Sub New(ByVal rate As Integer, ByVal bits As Integer, ByVal channels As Integer)
  '    wFormatTag = CShort(WaveFormats.Pcm)
  '    nChannels = CShort(channels)
  '    nSamplesPerSec = rate
  '    wBitsPerSample = CShort(bits)
  '    cbSize = 0
  '    nBlockAlign = CShort(channels * (bits \ 8))
  '    nAvgBytesPerSec = nSamplesPerSec * nBlockAlign
  '  End Sub
  'End Class

  Public Enum WaveOutOpenFlags
    WAVE_FORMAT_QUERY = &H1
    WAVE_ALLOWSYNC = &H2
    WAVE_MAPPED = &H4
    WAVE_FORMAT_DIRECT = &H8
    WAVE_FORMAT_DIRECT_QUERY = &H10
  End Enum

  '<StructLayout(LayoutKind.Sequential)> _
  'Public Structure WaveHdr
  '  Public lpData As IntPtr
  '  Public dwBufferLength As Integer
  '  Public dwBytesRecorded As Integer
  '  Public dwUser As IntPtr
  '  Public dwFlags As Integer
  '  Public dwLoops As Integer
  '  Public lpNext As IntPtr
  '  Public reserved As IntPtr
  'End Structure

  <StructLayout(LayoutKind.Sequential)>
  Public Structure WAVEHDR
    Public lpData As IntPtr
    Public dwBufferLength As UInteger
    Public dwBytesRecorded As UInteger
    Public dwUser As IntPtr
    Public dwFlags As UInteger
    Public dwLoops As UInteger
    Public lpNext As IntPtr
    Public reserved As IntPtr
  End Structure

  'Public Class WaveHdrClass
  '  Public header As WaveHdr

  '  Public Sub New()
  '    header.lpData = IntPtr.Zero
  '    header.dwBufferLength = 0
  '    header.dwBytesRecorded = 0
  '    header.dwUser = IntPtr.Zero
  '    header.dwFlags = 0
  '    header.dwLoops = 0
  '    header.lpNext = IntPtr.Zero
  '    header.reserved = IntPtr.Zero
  '  End Sub

  '  Public Sub New(bufferPtr As IntPtr, bufferSize As Integer)
  '    header.lpData = bufferPtr
  '    header.dwBufferLength = bufferSize
  '    header.dwBytesRecorded = 0
  '    header.dwUser = IntPtr.Zero
  '    header.dwFlags = 0
  '    header.dwLoops = 0
  '    header.lpNext = IntPtr.Zero
  '    header.reserved = IntPtr.Zero
  '  End Sub
  'End Class

  Public Class WaveOutException
    Inherits Exception
    Private _errorCode As Integer

    Public Sub New(ByVal errorCode As Integer)
      MyBase.New($"WaveOut Error: {errorCode}")
      _errorCode = errorCode
    End Sub

    Public ReadOnly Property ErrorCode() As Integer
      Get
        Return _errorCode
      End Get
    End Property
  End Class

  Public Class WaveOut
    Private _hWaveOut As IntPtr = IntPtr.Zero
    Private _isOpen As Boolean = False
    Private _isPlaying As Boolean = False
    Private _format As WAVEFORMATEX

    Public Event PlaybackStopped As EventHandler

    Public ReadOnly Property IsOpen() As Boolean
      Get
        Return _isOpen
      End Get
    End Property

    Public ReadOnly Property IsPlaying() As Boolean
      Get
        Return _isPlaying
      End Get
    End Property

    Public ReadOnly Property SampleRate() As Integer
      Get
        Return _format.nSamplesPerSec
      End Get
    End Property

    Public ReadOnly Property BitsPerSample() As Integer
      Get
        Return _format.wBitsPerSample
      End Get
    End Property

    Public ReadOnly Property Channels() As Integer
      Get
        Return _format.nChannels
      End Get
    End Property

    Public ReadOnly Property Handle() As IntPtr
      Get
        Return _hWaveOut
      End Get
    End Property

    Public Sub New()
    End Sub

    Public Sub Init(ByVal waveFormat As WAVEFORMATEX)
      If _isOpen Then
        Throw New InvalidOperationException("WaveOut already open")
      End If

      _format = waveFormat

      Dim formatSize As Integer = Marshal.SizeOf(GetType(WAVEFORMATEX))
      'Dim formatPtr As IntPtr = Marshal.AllocHGlobal(formatSize)
      Try
        'Marshal.StructureToPtr(_format, formatPtr, False)

        'Dim ptr As IntPtr = IntPtr.Zero
        'Dim result As Integer = WaveNative.waveOutOpen(ptr, -1, formatPtr, IntPtr.Zero, IntPtr.Zero, WaveOutOpenFlags.WAVE_FORMAT_DIRECT Or WaveOutOpenFlags.WAVE_ALLOWSYNC)

        Dim hWaveOut = IntPtr.Zero
        Dim result = waveOutOpen(hWaveOut, UInt32.MaxValue, waveFormat, IntPtr.Zero, IntPtr.Zero, 0)

        _hWaveOut = hWaveOut 'ptr

        If result <> 0 Then
          Throw New WaveOutException(result)
        End If

        _isOpen = True
      Finally
        'Marshal.FreeHGlobal(formatPtr)
      End Try
    End Sub

    Public Sub Init(ByVal sampleRate As Integer, ByVal bitsPerSample As Short, ByVal channels As Short)
      Dim format As New WAVEFORMATEX(sampleRate, bitsPerSample, channels)
      Init(format)
    End Sub

    Public Sub Dispose()
      If _isOpen Then
        [Stop]()
        Close()
      End If
    End Sub

    Public Sub Close()
      If _isOpen AndAlso _hWaveOut <> IntPtr.Zero Then
        If _isPlaying Then
          waveOutReset(_hWaveOut)
        End If
        WaveNative.waveOutClose(_hWaveOut)
        _hWaveOut = IntPtr.Zero
        _isOpen = False
      End If
    End Sub

    Public Sub Play()
      If Not _isOpen Then
        Throw New InvalidOperationException("WaveOut not open")
      End If

      If _hWaveOut <> IntPtr.Zero Then
        WaveNative.waveOutRestart(_hWaveOut)
        _isPlaying = True
      End If
    End Sub

    Public Sub [Stop]()
      If _isOpen AndAlso _hWaveOut <> IntPtr.Zero Then
        WaveNative.waveOutPause(_hWaveOut)
        _isPlaying = False
      End If
    End Sub

    Public Sub Pause()
      If _isOpen AndAlso _hWaveOut <> IntPtr.Zero Then
        ' Use waveOutReset to stop playback  
        WaveNative.waveOutReset(_hWaveOut)
        _isPlaying = False
      End If
    End Sub

    Public Sub Restart()
      If _isOpen AndAlso _hWaveOut <> IntPtr.Zero Then
        WaveNative.waveOutRestart(_hWaveOut)
        _isPlaying = True
      End If
    End Sub

    Public Sub Reset()
      If _isOpen AndAlso _hWaveOut <> IntPtr.Zero Then
        WaveNative.waveOutReset(_hWaveOut)
        _isPlaying = False
      End If
    End Sub

    ''' <summary>Bytes the device has actually played since it was opened (-1 if unavailable).</summary>
    Public Function GetPositionBytes() As Long
      If Not _isOpen OrElse _hWaveOut = IntPtr.Zero Then Return -1
      Dim p As IntPtr = Marshal.AllocHGlobal(16)
      Try
        Marshal.WriteInt64(p, 0, 0L)
        Marshal.WriteInt64(p, 8, 0L)
        Marshal.WriteInt32(p, 0, 4) ' TIME_BYTES
        If WaveNative.waveOutGetPosition(_hWaveOut, p, 12UI) <> MMRESULT.MMSYSERR_NOERROR Then Return -1
        If Marshal.ReadInt32(p, 0) <> 4 Then Return -1
        Return CLng(CUInt(Marshal.ReadInt32(p, 4)))
      Finally
        Marshal.FreeHGlobal(p)
      End Try
    End Function

    Public Sub WriteBuffer(ByVal buffer As WaveOutBuffer)
      If _isOpen AndAlso _hWaveOut <> IntPtr.Zero Then
        WaveNative.waveOutWrite(_hWaveOut, buffer.Header, 48)
        buffer.MarkQueued()
      End If
    End Sub
  End Class

  Public Class WaveOutBuffer
    Private _waveOut As WaveOut
    Private _headerPtr As IntPtr
    Private _buffer() As Byte
    Private _bufferSize As Integer
    Private _isPrepared As Boolean = False
    Private _isQueued As Boolean = False

    Private Const HeaderSize As Integer = 48 ' WAVEHDR on 64-bit

    Public Sub New(ByVal waveOut As WaveOut, ByVal bufferSize As Integer)
      _waveOut = waveOut
      _bufferSize = bufferSize
      _buffer = New Byte(bufferSize - 1) {}
      _headerPtr = Marshal.AllocHGlobal(HeaderSize)
      For i As Integer = 0 To HeaderSize - 8 Step 8
        Marshal.WriteInt64(_headerPtr, i, 0L)
      Next
      ' Initialize header fields
      Marshal.WriteIntPtr(_headerPtr, 0, Marshal.AllocHGlobal(bufferSize)) ' lpData
      Marshal.WriteInt32(_headerPtr, 8, bufferSize) ' dwBufferLength
      Marshal.WriteInt32(_headerPtr, 12, 0) ' dwBytesRecorded
      Marshal.WriteIntPtr(_headerPtr, 16, IntPtr.Zero) ' dwUser
      Marshal.WriteInt32(_headerPtr, 24, 0) ' dwFlags
      Marshal.WriteInt32(_headerPtr, 28, 0) ' dwLoops
      Marshal.WriteIntPtr(_headerPtr, 32, IntPtr.Zero) ' lpNext
      Marshal.WriteIntPtr(_headerPtr, 40, IntPtr.Zero) ' reserved
    End Sub

    Public ReadOnly Property Buffer() As Byte()
      Get
        Return _buffer
      End Get
    End Property

    Public ReadOnly Property BufferPtr() As IntPtr
      Get
        Return Marshal.ReadIntPtr(_headerPtr, 0)
      End Get
    End Property

    Public ReadOnly Property BufferSize() As Integer
      Get
        Return _bufferSize
      End Get
    End Property

    Public ReadOnly Property IsQueued() As Boolean
      Get
        Return _isQueued
      End Get
    End Property

    ''' <summary>True once the driver has finished playing the buffer (WHDR_DONE).</summary>
    Public ReadOnly Property IsDone() As Boolean
      Get
        Return (Marshal.ReadInt32(_headerPtr, 24) And 1) <> 0
      End Get
    End Property

    Public ReadOnly Property IsPrepared() As Boolean
      Get
        Return _isPrepared
      End Get
    End Property

    Public ReadOnly Property Header() As IntPtr
      Get
        Return _headerPtr
      End Get
    End Property

    Public Sub Prepare()
      If Not _isPrepared Then
        Marshal.WriteInt32(_headerPtr, 24, 0) ' dwFlags
        Dim result As Integer = WaveNative.waveOutPrepareHeader(_waveOut.Handle, _headerPtr, HeaderSize)
        _isPrepared = True
        _isQueued = False
      End If
    End Sub

    Public Sub Unprepare()
      If _isPrepared Then
        Dim result As Integer = WaveNative.waveOutUnprepareHeader(_waveOut.Handle, _headerPtr, HeaderSize)
        _isPrepared = False
      End If
    End Sub

    Public Sub MarkDone()
      _isQueued = False
    End Sub

    Public Sub MarkQueued()
      _isQueued = True
    End Sub

    Protected Overrides Sub Finalize()
      If _headerPtr <> IntPtr.Zero Then
        Marshal.FreeHGlobal(Marshal.ReadIntPtr(_headerPtr, 0)) ' free lpData
        Marshal.FreeHGlobal(_headerPtr)
      End If
    End Sub
  End Class

  Module WaveNative

  <DllImport("winmm.dll", SetLastError:=True)>
  Public Function waveOutGetNumDevs() As Integer
  End Function

  <DllImport("winmm.dll", CharSet:=CharSet.Unicode)>
  Public Function waveOutGetDevCaps(ByVal uDeviceID As IntPtr, ByVal pwoc As IntPtr, ByVal cbwoc As Integer) As Integer
  End Function

  '<DllImport("winmm.dll", CharSet:=CharSet.Ansi)> _
  'Public Function waveOutOpen(ByRef phwo As IntPtr, ByVal uDeviceID As Integer, ByVal pwfx As IntPtr, ByVal dwCallback As IntPtr, ByVal dwInstance As IntPtr, ByVal dwFlags As Integer) As Integer
  'End Function

  <DllImport("winmm.dll", SetLastError:=True, CharSet:=CharSet.Auto)>
  Public Function waveOutOpen(
        ByRef phwo As IntPtr,
        uDeviceID As UInteger,
        ByRef pwfx As WAVEFORMATEX,
        dwCallback As IntPtr,
        dwInstance As IntPtr,
        fdwOpen As UInteger) As MMRESULT
  End Function

  '<DllImport("winmm.dll")> _
  'Public Function waveOutClose(ByVal hwo As IntPtr) As Integer
  'End Function

  <DllImport("winmm.dll", SetLastError:=True)>
  Public Function waveOutClose(hwo As IntPtr) As MMRESULT
  End Function

  <DllImport("winmm.dll", SetLastError:=True)>
  Public Function waveOutPrepareHeader(hwo As IntPtr, pwh As IntPtr, cbwh As UInteger) As MMRESULT
  End Function

  '<DllImport("winmm.dll", SetLastError:=True)>
  'Public Function waveOutPrepareHeader(hwo As IntPtr, ByRef pwh As WAVEHDR, cbwh As UInteger) As MMRESULT
  'End Function

  <DllImport("winmm.dll", SetLastError:=True)>
  Public Function waveOutUnprepareHeader(hwo As IntPtr, pwh As IntPtr, cbwh As UInteger) As MMRESULT
  End Function

  '<DllImport("winmm.dll", SetLastError:=True)>
  'Public Function waveOutUnprepareHeader(hwo As IntPtr, ByRef pwh As WAVEHDR, cbwh As UInteger) As MMRESULT
  'End Function

  <DllImport("winmm.dll", SetLastError:=True)>
  Public Function waveOutWrite(hwo As IntPtr, pwh As IntPtr, cbwh As UInteger) As MMRESULT
  End Function

  '<DllImport("winmm.dll", SetLastError:=True)>
  'Public Function waveOutWrite(hwo As IntPtr, ByRef pwh As WAVEHDR, cbwh As UInteger) As MMRESULT
  'End Function

  <DllImport("winmm.dll", SetLastError:=True)>
  Public Function waveOutPause(hwo As IntPtr) As Integer
  End Function

  <DllImport("winmm.dll", SetLastError:=True)>
  Public Function waveOutRestart(hwo As IntPtr) As Integer
  End Function

  '<DllImport("winmm.dll")> _
  'Public Function waveOutReset(ByVal hwo As IntPtr) As Integer
  'End Function

  <DllImport("winmm.dll", SetLastError:=True)>
  Public Function waveOutReset(hwo As IntPtr) As MMRESULT
  End Function

  <DllImport("winmm.dll", SetLastError:=True)>
  Public Function waveOutGetPosition(hwo As IntPtr, pmmt As IntPtr, cbmmt As UInteger) As MMRESULT
  End Function

End Module

End Namespace
