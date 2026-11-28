Imports System.Runtime.InteropServices
Imports SDL2

Namespace RhythmMachine

  ''' <summary>
  ''' Window decorations the OS draws: the icon and (on Windows) a dark title bar.
  ''' </summary>
  Public Module WindowChrome

    Private Const DWMWA_USE_IMMERSIVE_DARK_MODE As Integer = 20
    Private Const DWMWA_BORDER_COLOR As Integer = 34
    Private Const DWMWA_CAPTION_COLOR As Integer = 35
    Private Const DWMWA_TEXT_COLOR As Integer = 36

    <DllImport("dwmapi.dll")>
    Private Function DwmSetWindowAttribute(hwnd As IntPtr, attribute As Integer, ByRef value As Integer, size As Integer) As Integer
    End Function

    ''' <summary>Sets the title-bar icon from the embedded 64x64 BGRA image (icon.bin).</summary>
    Public Sub SetIcon(window As IntPtr)
      Dim pixels As Byte()
      Using s = GetType(BitmapFont).Assembly.GetManifestResourceStream("icon.bin")
        If s Is Nothing Then Return
        pixels = New Byte(CInt(s.Length) - 1) {}
        s.ReadExactly(pixels, 0, pixels.Length)
      End Using

      Dim h = GCHandle.Alloc(pixels, GCHandleType.Pinned)
      Try
        Dim surface = SDL.SDL_CreateRGBSurfaceFrom(h.AddrOfPinnedObject(), 64, 64, 32, 64 * 4,
                                                   &HFF0000UI, &HFF00UI, &HFFUI, &HFF000000UI)
        If surface <> IntPtr.Zero Then
          SDL.SDL_SetWindowIcon(window, surface) ' SDL copies the pixels, so the surface can go
          SDL.SDL_FreeSurface(surface)
        End If
      Finally
        h.Free()
      End Try
    End Sub

    ''' <summary>
    ''' Makes the title bar match the window: dark mode (Windows 10 1809+), and on Windows 11
    ''' the caption, text and border colours as well. Does nothing on other systems.
    ''' </summary>
    Public Sub UseDarkTitleBar(window As IntPtr, caption As Rgb, text As Rgb)
      If Not RuntimeInformation.IsOSPlatform(OSPlatform.Windows) Then Return
      Try
        Dim info As New SDL.SDL_SysWMinfo()
        SDL.SDL_GetVersion(info.version)
        If SDL.SDL_GetWindowWMInfo(window, info) = SDL.SDL_bool.SDL_FALSE Then Return
        Dim hwnd = info.info.win.window

        Dim dark = 1
        DwmSetWindowAttribute(hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE, dark, 4)
        Dim cap = ColorRef(caption)
        DwmSetWindowAttribute(hwnd, DWMWA_CAPTION_COLOR, cap, 4)
        DwmSetWindowAttribute(hwnd, DWMWA_BORDER_COLOR, cap, 4)
        Dim ink = ColorRef(text)
        DwmSetWindowAttribute(hwnd, DWMWA_TEXT_COLOR, ink, 4)
      Catch ex As Exception
        ' older Windows without these attributes: keep the default title bar
      End Try
    End Sub

    Private Function ColorRef(c As Rgb) As Integer
      Return c.R Or (CInt(c.G) << 8) Or (CInt(c.B) << 16)
    End Function

  End Module

End Namespace
