Imports SDL2

Namespace RhythmMachine

  ''' <summary>A colour, as used by the drawing helpers.</summary>
  Public Structure Rgb
    Public ReadOnly R As Byte
    Public ReadOnly G As Byte
    Public ReadOnly B As Byte

    Public Sub New(r As Integer, g As Integer, b As Integer)
      Me.R = CByte(Math.Max(0, Math.Min(255, r)))
      Me.G = CByte(Math.Max(0, Math.Min(255, g)))
      Me.B = CByte(Math.Max(0, Math.Min(255, b)))
    End Sub

    ''' <summary>Moves each channel towards white (amount &gt; 0) or black (amount &lt; 0).</summary>
    Public Function Shade(amount As Integer) As Rgb
      Return New Rgb(R + amount, G + amount, B + amount)
    End Function
  End Structure

  ''' <summary>The colours of the window.</summary>
  Public Module Theme

    Public ReadOnly Background As New Rgb(30, 31, 34)
    Public ReadOnly Panel As New Rgb(40, 41, 45)
    Public ReadOnly PadOff As New Rgb(58, 60, 66)
    Public ReadOnly PadOffAlt As New Rgb(70, 72, 79)
    Public ReadOnly PadHover As New Rgb(88, 91, 100)
    Public ReadOnly PadOn As New Rgb(0, 127, 255)
    Public ReadOnly Playhead As New Rgb(52, 54, 60)
    Public ReadOnly TextBright As New Rgb(228, 230, 234)
    Public ReadOnly TextDim As New Rgb(132, 136, 144)
    Public ReadOnly Accent As New Rgb(0, 127, 255)
    Public ReadOnly MuteColor As New Rgb(226, 74, 92)
    Public ReadOnly SoloColor As New Rgb(238, 190, 52)
    Public ReadOnly Edge As New Rgb(86, 88, 96)

  End Module

  ''' <summary>Small drawing helpers over an SDL renderer.</summary>
  Public Module Gfx

    Public Sub Fill(renderer As IntPtr, x As Integer, y As Integer, w As Integer, h As Integer, c As Rgb)
      SDL.SDL_SetRenderDrawColor(renderer, c.R, c.G, c.B, 255)
      Dim r As New SDL.SDL_Rect With {.x = x, .y = y, .w = w, .h = h}
      SDL.SDL_RenderFillRect(renderer, r)
    End Sub

    ''' <summary>A filled rectangle with its four corner pixels left out.</summary>
    Public Sub FillRound(renderer As IntPtr, x As Integer, y As Integer, w As Integer, h As Integer, c As Rgb)
      Fill(renderer, x + 1, y, w - 2, h, c)
      Fill(renderer, x, y + 1, w, h - 2, c)
    End Sub

    ''' <summary>One-pixel outline covering exactly the given rectangle.</summary>
    Public Sub Outline(renderer As IntPtr, x As Integer, y As Integer, w As Integer, h As Integer, c As Rgb)
      SDL.SDL_SetRenderDrawColor(renderer, c.R, c.G, c.B, 255)
      Dim r As New SDL.SDL_Rect With {.x = x, .y = y, .w = w, .h = h}
      SDL.SDL_RenderDrawRect(renderer, r)
    End Sub

    Public Sub Line(renderer As IntPtr, x1 As Integer, y1 As Integer, x2 As Integer, y2 As Integer, c As Rgb)
      SDL.SDL_SetRenderDrawColor(renderer, c.R, c.G, c.B, 255)
      SDL.SDL_RenderDrawLine(renderer, x1, y1, x2, y2)
    End Sub

    Public Function Inside(px As Integer, py As Integer, x As Integer, y As Integer, w As Integer, h As Integer) As Boolean
      Return px >= x AndAlso px < x + w AndAlso py >= y AndAlso py < y + h
    End Function

    ''' <summary>Text centred in a rectangle.</summary>
    Public Sub DrawCentered(renderer As IntPtr, font As BitmapFont, text As String, x As Integer, y As Integer, w As Integer, h As Integer, c As Rgb)
      font.Draw(renderer, text, x + (w - font.Measure(text)) \ 2, y + (h - font.LineHeight) \ 2, c.R, c.G, c.B)
    End Sub

  End Module

  ''' <summary>The "File / Exit" menu strip.</summary>
  Public Class MenuStrip

    Public Const BarHeight As Integer = 24
    Private Const FileX As Integer = 4
    Private Const FileY As Integer = 2
    Private Const FileW As Integer = 37
    Private Const FileH As Integer = 20
    Private Const DropX As Integer = 4
    Private Const DropY As Integer = 22
    Private Const DropW As Integer = 96
    Private Const DropH As Integer = 28
    Private Const ItemX As Integer = 6
    Private Const ItemY As Integer = 24
    Private Const ItemW As Integer = 92
    Private Const ItemH As Integer = 22

    Public IsOpen As Boolean
    Private _hotFile As Boolean
    Private _hotExit As Boolean

    Public Sub MouseMove(px As Integer, py As Integer)
      _hotFile = Inside(px, py, FileX, FileY, FileW, FileH)
      _hotExit = IsOpen AndAlso Inside(px, py, ItemX, ItemY, ItemW, ItemH)
    End Sub

    ''' <summary>Handles a left click. Returns True when Exit was chosen.</summary>
    Public Function MouseDown(px As Integer, py As Integer) As Boolean
      If Inside(px, py, FileX, FileY, FileW, FileH) Then
        IsOpen = Not IsOpen
        Return False
      End If
      Dim chosen = IsOpen AndAlso Inside(px, py, ItemX, ItemY, ItemW, ItemH)
      IsOpen = False
      _hotExit = False
      Return chosen
    End Function

    ''' <summary>True when a click at this point belongs to the menu (so the rest of the window ignores it).</summary>
    Public Function Captures(px As Integer, py As Integer) As Boolean
      Return IsOpen OrElse Inside(px, py, FileX, FileY, FileW, FileH)
    End Function

    Public Sub Draw(renderer As IntPtr, font As BitmapFont, width As Integer)
      Fill(renderer, 0, 0, width, BarHeight, New Rgb(22, 23, 26))
      If _hotFile OrElse IsOpen Then
        FillRound(renderer, FileX, FileY, FileW, FileH, New Rgb(62, 64, 72))
      End If
      DrawCentered(renderer, font, "File", FileX, FileY, FileW, FileH, TextBright)
    End Sub

    ''' <summary>Drawn last so it sits over the rest of the window.</summary>
    Public Sub DrawDropDown(renderer As IntPtr, font As BitmapFont)
      If Not IsOpen Then Return
      Fill(renderer, DropX, DropY, DropW, DropH, New Rgb(44, 45, 50))
      Outline(renderer, DropX, DropY, DropW, DropH, Edge)
      If _hotExit Then
        Fill(renderer, ItemX, ItemY, ItemW, ItemH, New Rgb(70, 73, 82))
      End If
      font.Draw(renderer, "Exit", ItemX + 26, ItemY + (ItemH - font.LineHeight) \ 2, TextBright.R, TextBright.G, TextBright.B)
    End Sub

  End Class

End Namespace
