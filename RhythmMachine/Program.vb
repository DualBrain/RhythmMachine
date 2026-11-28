Imports SDL2

Namespace RhythmMachine

  Public Module Program

    Public Function Main(args As String()) As Integer
      ' like a normal Windows window, the click that activates the window also counts
      SDL.SDL_SetHint(SDL.SDL_HINT_MOUSE_FOCUS_CLICKTHROUGH, "1")
      ' SDL turns the screen saver off by default; this is a normal desktop app, so leave it on
      SDL.SDL_SetHint(SDL.SDL_HINT_VIDEO_ALLOW_SCREENSAVER, "1")
      ' draw at the monitor's real resolution instead of letting Windows stretch a 96 dpi picture
      SDL.SDL_SetHint("SDL_WINDOWS_DPI_AWARENESS", "permonitorv2")
      If SDL.SDL_Init(SDL.SDL_INIT_VIDEO) <> 0 Then
        Console.Error.WriteLine("SDL_Init failed: " & SDL.SDL_GetError())
        Return 1
      End If
      SDL.SDL_EnableScreenSaver()
      Try
        Using window As New MainWindow(SessionStore.Load())
          window.Run()
        End Using
      Catch ex As Exception
        ' say what went wrong instead of vanishing
        SDL.SDL_ShowSimpleMessageBox(SDL.SDL_MessageBoxFlags.SDL_MESSAGEBOX_ERROR, "Rhythm Machine", ex.ToString(), IntPtr.Zero)
        Return 2
      Finally
        SDL.SDL_Quit()
      End Try
      Return 0
    End Function

  End Module

End Namespace
