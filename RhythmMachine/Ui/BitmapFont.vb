Imports System.IO
Imports System.IO.Compression
Imports System.Runtime.InteropServices
Imports SDL2

Namespace RhythmMachine

  ''' <summary>
  ''' A pre-rasterised proportional font (Assets\font.bin, made by tools\make_font.py), drawn from SDL textures.
  ''' The file holds the same glyphs at many pixel sizes. Layout is always measured at the 12 px reference
  ''' size, and text is drawn with the size closest to the current window scale so it stays sharp.
  ''' </summary>
  Public Class BitmapFont
    Implements IDisposable

    Private Const ReferenceSize As Integer = 12

    Private Structure Glyph
      Public Advance As Integer
      Public SrcX As Integer
      Public SrcY As Integer
      Public W As Integer
      Public H As Integer
      Public OffX As Integer
      Public OffY As Integer
    End Structure

    Private Class Strike
      Public Size As Integer
      Public ReadOnly Glyphs(94) As Glyph
      Public Ascent As Integer
      Public Descent As Integer
      Public AtlasWidth As Integer
      Public AtlasHeight As Integer
      Public Alpha() As Byte
      Public Texture As IntPtr
    End Class

    Private ReadOnly _strikes As New List(Of Strike)
    Private _reference As Strike
    Private _scale As Single = 1.0F

    Public Sub New(renderer As IntPtr)
      Using raw = GetType(BitmapFont).Assembly.GetManifestResourceStream("font.bin")
        Using gz As New GZipStream(raw, CompressionMode.Decompress)
          Using r As New BinaryReader(gz)
            Dim strikeCount = r.ReadInt32()
            For s = 0 To strikeCount - 1
              Dim k As New Strike
              k.Size = r.ReadInt32()
              Dim count = r.ReadInt32()
              k.Ascent = r.ReadInt32()
              k.Descent = r.ReadInt32()
              k.AtlasWidth = r.ReadInt32()
              k.AtlasHeight = r.ReadInt32()
              For i = 0 To count - 1
                r.ReadInt32() ' character code (index = code - 32)
                Dim g As New Glyph
                g.Advance = r.ReadInt32()
                g.SrcX = r.ReadInt32()
                g.SrcY = r.ReadInt32()
                g.W = r.ReadInt32()
                g.H = r.ReadInt32()
                g.OffX = r.ReadInt32()
                g.OffY = r.ReadInt32()
                k.Glyphs(i) = g
              Next
              k.Alpha = r.ReadBytes(k.AtlasWidth * k.AtlasHeight)
              _strikes.Add(k)
              If k.Size = ReferenceSize Then _reference = k
            Next
          End Using
        End Using
      End Using
    End Sub

    ''' <summary>Device pixels per layout unit; picks the sharpest glyph size for it.</summary>
    Public Property Scale As Single
      Get
        Return _scale
      End Get
      Set(value As Single)
        _scale = Math.Max(0.1F, value)
      End Set
    End Property

    ''' <summary>Height of a line of text in layout units.</summary>
    Public ReadOnly Property LineHeight As Integer
      Get
        Return _reference.Ascent + _reference.Descent
      End Get
    End Property

    ''' <summary>Width of the text in layout units.</summary>
    Public Function Measure(text As String) As Integer
      Dim w = 0
      For Each ch In text
        w += _reference.Glyphs(IndexOf(ch)).Advance
      Next
      Return w
    End Function

    Private Shared Function IndexOf(ch As Char) As Integer
      Dim i = AscW(ch) - 32
      If i < 0 OrElse i > 94 Then i = AscW("?"c) - 32
      Return i
    End Function

    Private Function PickStrike() As Strike
      Dim wanted = ReferenceSize * _scale
      Dim best = _strikes(0)
      For Each k In _strikes
        If Math.Abs(k.Size - wanted) < Math.Abs(best.Size - wanted) Then best = k
      Next
      Return best
    End Function

    Private Function TextureOf(k As Strike, renderer As IntPtr) As IntPtr
      If k.Texture = IntPtr.Zero Then
        ' white pixels with the glyph coverage as alpha; the draw colour is applied with a colour mod
        Dim pixels(k.AtlasWidth * k.AtlasHeight - 1) As UInteger
        For i = 0 To pixels.Length - 1
          pixels(i) = (CUInt(k.Alpha(i)) << 24) Or &HFFFFFFUI
        Next
        k.Texture = SDL.SDL_CreateTexture(renderer, SDL.SDL_PIXELFORMAT_ARGB8888, CInt(SDL.SDL_TextureAccess.SDL_TEXTUREACCESS_STATIC), k.AtlasWidth, k.AtlasHeight)
        Dim h = GCHandle.Alloc(pixels, GCHandleType.Pinned)
        Try
          SDL.SDL_UpdateTexture(k.Texture, IntPtr.Zero, h.AddrOfPinnedObject(), k.AtlasWidth * 4)
        Finally
          h.Free()
        End Try
        SDL.SDL_SetTextureBlendMode(k.Texture, SDL.SDL_BlendMode.SDL_BLENDMODE_BLEND)
      End If
      Return k.Texture
    End Function

    ''' <summary>
    ''' Draws text with its top-left corner at (x, y) in layout units. The renderer is expected to be
    ''' scaled by <see cref="Scale"/>; glyphs are placed on whole device pixels with that scale lifted.
    ''' </summary>
    Public Sub Draw(renderer As IntPtr, text As String, x As Integer, y As Integer, r As Byte, g As Byte, b As Byte)
      Dim strike = PickStrike()
      Dim texture = TextureOf(strike, renderer)
      SDL.SDL_SetTextureColorMod(texture, r, g, b)

      SDL.SDL_RenderSetScale(renderer, 1.0F, 1.0F)
      Dim pen As Double = x * _scale
      Dim baseline = CInt(Math.Round(y * _scale)) + strike.Ascent
      For Each ch In text
        Dim i = IndexOf(ch)
        Dim gl = strike.Glyphs(i)
        If gl.W > 0 Then
          Dim src As New SDL.SDL_Rect With {.x = gl.SrcX, .y = gl.SrcY, .w = gl.W, .h = gl.H}
          Dim dst As New SDL.SDL_Rect With {.x = CInt(Math.Round(pen)) + gl.OffX, .y = baseline + gl.OffY, .w = gl.W, .h = gl.H}
          SDL.SDL_RenderCopy(renderer, texture, src, dst)
        End If
        pen += _reference.Glyphs(i).Advance * _scale ' layout advance, so text width does not depend on the strike
      Next
      SDL.SDL_RenderSetScale(renderer, _scale, _scale)
    End Sub

    Public Sub Dispose() Implements IDisposable.Dispose
      For Each k In _strikes
        If k.Texture <> IntPtr.Zero Then
          SDL.SDL_DestroyTexture(k.Texture)
          k.Texture = IntPtr.Zero
        End If
      Next
    End Sub

  End Class

End Namespace
