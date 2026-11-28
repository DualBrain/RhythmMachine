Imports System.IO
Imports System.IO.Compression
Imports SkiaSharp

''' <summary>
''' Regenerates RhythmMachine's binary assets:
'''   font  [ttf]   Assets/font.bin  the glyphs of a font pre-rendered at several pixel sizes
'''   icon          Assets/app.ico and Assets/icon.bin  the application icon
'''   all           both
''' Run from anywhere inside the repository:  dotnet run --project tools/AssetTool -- all
''' </summary>
Module Program

  Function Main(args As String()) As Integer
    Dim command = If(args.Length > 0, args(0).ToLowerInvariant(), "")
    Dim assets = Path.Combine(FindRepositoryRoot(), "RhythmMachine", "Assets")
    Select Case command
      Case "font"
        FontStrikes.Generate(If(args.Length > 1, args(1), FontStrikes.DefaultFontPath), Path.Combine(assets, "font.bin"))
      Case "icon"
        IconMaker.Generate(assets)
      Case "all"
        FontStrikes.Generate(If(args.Length > 1, args(1), FontStrikes.DefaultFontPath), Path.Combine(assets, "font.bin"))
        IconMaker.Generate(assets)
      Case Else
        Console.WriteLine("usage: assettool font [ttf-file] | icon | all")
        Return 1
    End Select
    Return 0
  End Function

  Private Function FindRepositoryRoot() As String
    Dim dir = New DirectoryInfo(Directory.GetCurrentDirectory())
    Do While dir IsNot Nothing
      If File.Exists(Path.Combine(dir.FullName, "RhythmMachine.sln")) Then Return dir.FullName
      dir = dir.Parent
    Loop
    Throw New InvalidOperationException("Run this from inside the repository (RhythmMachine.sln was not found above the current folder).")
  End Function

End Module

''' <summary>
''' Renders ASCII 32..126 of a font at several pixel sizes into one gzip file: for every size ("strike") the glyph
''' metrics and a single alpha atlas. 12 is the size the layout is designed for; the others serve scaled and
''' high-DPI windows.
''' </summary>
Module FontStrikes

  Public ReadOnly Property DefaultFontPath As String
    Get
      Return If(OperatingSystem.IsWindows(), "C:\Windows\Fonts\NotoSans-Regular.ttf", "/usr/share/fonts/truetype/noto/NotoSans-Regular.ttf")
    End Get
  End Property

  Private ReadOnly s_sizes() As Integer = {10, 11, 12, 13, 14, 15, 16, 18, 20, 22, 24, 27, 30, 33, 36, 40, 44, 48, 56, 64}

  Public Sub Generate(ttf As String, outputPath As String)
    If Not File.Exists(ttf) Then Throw New FileNotFoundException("Font file not found (pass its path as the second argument).", ttf)
    Using typeface = SKTypeface.FromFile(ttf)
      If typeface Is Nothing Then Throw New InvalidOperationException("Could not load the font: " & ttf)
      Dim raw As New MemoryStream
      Using w As New BinaryWriter(raw)
        w.Write(s_sizes.Length)
        For Each size In s_sizes
          WriteStrike(w, typeface, size)
        Next
      End Using
      Dim blob = raw.ToArray()
      Using file As New FileStream(outputPath, FileMode.Create)
        Using gz As New GZipStream(file, CompressionLevel.SmallestSize)
          gz.Write(blob, 0, blob.Length)
        End Using
      End Using
      Console.WriteLine("strikes {0} raw {1} gz {2}", s_sizes.Length, blob.Length, New FileInfo(outputPath).Length)
    End Using
  End Sub

  Private Sub WriteStrike(w As BinaryWriter, typeface As SKTypeface, size As Integer)
    Using font As New SKFont(typeface, size)
      font.Edging = SKFontEdging.Antialias
      font.Subpixel = False ' glyphs sit on whole pixels
      font.Hinting = SKFontHinting.Normal
      font.LinearMetrics = False

      Dim ascent = CInt(Math.Ceiling(-font.Metrics.Ascent))
      Dim descent = CInt(Math.Ceiling(font.Metrics.Descent))
      Dim height = ascent + descent + 2
      Dim baseline = 1 + ascent

      Dim glyphs As New List(Of Integer())
      Dim atlas As New SKBitmap(size * 100, height, SKColorType.Alpha8, SKAlphaType.Premul)
      Dim x = 0
      Using canvas As New SKCanvas(atlas)
        Using paint As New SKPaint With {.Color = SKColors.White, .IsAntialias = True}
          For code = 32 To 126
            Dim ch = ChrW(code).ToString()
            Dim bounds As SKRect
            Dim advance = CInt(Math.Round(font.MeasureText(ch, bounds, paint)))
            Dim l = CInt(Math.Floor(bounds.Left))
            Dim t = CInt(Math.Floor(bounds.Top))
            Dim r = CInt(Math.Ceiling(bounds.Right))
            Dim b = CInt(Math.Ceiling(bounds.Bottom))
            Dim gw = Math.Max(0, r - l)
            Dim gh = Math.Max(0, b - t)
            If gw > 0 AndAlso gh > 0 Then
              Dim ox = x - Math.Min(l, 0)
              canvas.DrawText(ch, ox, baseline, font, paint)
              glyphs.Add({code, advance, ox + l, baseline + t, gw, gh, l, t})
              x = ox + r + 2
            Else
              glyphs.Add({code, advance, 0, 0, 0, 0, 0, 0})
            End If
          Next
        End Using
      End Using

      Dim atlasWidth = x + 1
      w.Write(size)
      w.Write(glyphs.Count)
      w.Write(ascent)
      w.Write(descent)
      w.Write(atlasWidth)
      w.Write(height)
      For Each g In glyphs
        For Each v In g
          w.Write(v)
        Next
      Next

      ' the atlas rows, cropped to the used width
      Dim pixels = atlas.GetPixelSpan()
      For row = 0 To height - 1
        w.Write(pixels.Slice(row * atlas.RowBytes, atlasWidth))
      Next
      atlas.Dispose()
    End Using
  End Sub

End Module

''' <summary>
''' Draws the icon: a dark rounded square with a 4x4 grid of pads (some lit) and a playhead stripe, at every
''' size an .ico needs, plus a 64x64 raw BGRA copy that the program uses for its window icon.
''' </summary>
Module IconMaker

  Private Const Canvas As Single = 1024.0F
  Private ReadOnly s_background As New SKColor(30, 31, 34)
  Private ReadOnly s_edge As New SKColor(86, 88, 96)
  Private ReadOnly s_padOff As New SKColor(66, 68, 75)
  Private ReadOnly s_padOn As New SKColor(0, 127, 255)
  Private ReadOnly s_head As New SKColor(52, 54, 60)
  Private ReadOnly s_pattern() As String = {"1001", "0010", "1101", "0001"}

  Public Sub Generate(assetsFolder As String)
    Dim sizes = {16, 24, 32, 48, 64, 128, 256}
    Dim images As New List(Of Byte())
    For Each size In sizes
      Using bmp = Render(size, SKAlphaType.Premul)
        Using img = SKImage.FromBitmap(bmp)
          Using data = img.Encode(SKEncodedImageFormat.Png, 100)
            images.Add(data.ToArray())
          End Using
        End Using
      End Using
    Next
    WriteIco(Path.Combine(assetsFolder, "app.ico"), sizes, images)

    ' window icon: 64x64, bytes in B, G, R, A order, not premultiplied
    Using bmp = Render(64, SKAlphaType.Unpremul)
      Dim raw = bmp.Bytes
      File.WriteAllBytes(Path.Combine(assetsFolder, "icon.bin"), raw)
      Console.WriteLine("icon: {0} sizes, window icon {1} bytes", sizes.Length, raw.Length)
    End Using
  End Sub

  Private Function Render(size As Integer, alpha As SKAlphaType) As SKBitmap
    Dim bmp As New SKBitmap(New SKImageInfo(size, size, SKColorType.Bgra8888, alpha))
    Using c As New SKCanvas(bmp)
      c.Clear(SKColors.Transparent)
      c.Scale(size / Canvas)
      Draw(c)
    End Using
    Return bmp
  End Function

  Private Sub Draw(c As SKCanvas)
    Dim m = CSng(Canvas * 0.03)
    Fill(c, m, m, Canvas - m, Canvas - m, CSng(Canvas * 0.2), s_edge)
    Fill(c, m + 14, m + 14, Canvas - m - 14, Canvas - m - 14, CSng(Canvas * 0.18), s_background)

    Dim pad = CSng(Canvas * 0.16)
    Dim gap = CSng(Canvas * 0.045)
    Dim total = 4 * pad + 3 * gap
    Dim x0 = (Canvas - total) / 2
    Dim y0 = (Canvas - total) / 2

    ' playhead stripe behind the third column
    Dim sx = x0 + 2 * (pad + gap) - gap / 2
    Fill(c, sx, y0 - gap, sx + pad + gap, y0 + total + gap, CSng(Canvas * 0.03), s_head)

    For r = 0 To 3
      For col = 0 To 3
        Dim x = x0 + col * (pad + gap)
        Dim y = y0 + r * (pad + gap)
        Fill(c, x, y, x + pad, y + pad, CSng(Canvas * 0.025), If(s_pattern(r)(col) = "1"c, s_padOn, s_padOff))
      Next
    Next
  End Sub

  Private Sub Fill(c As SKCanvas, left As Single, top As Single, right As Single, bottom As Single, radius As Single, color As SKColor)
    Using paint As New SKPaint With {.Color = color, .IsAntialias = True, .Style = SKPaintStyle.Fill}
      c.DrawRoundRect(New SKRect(left, top, right, bottom), radius, radius, paint)
    End Using
  End Sub

  ''' <summary>An .ico file holding one PNG per size.</summary>
  Private Sub WriteIco(path As String, sizes() As Integer, images As List(Of Byte()))
    Using stream As New FileStream(path, FileMode.Create)
      Using w As New BinaryWriter(stream)
        w.Write(CUShort(0)) ' reserved
        w.Write(CUShort(1)) ' type: icon
        w.Write(CUShort(sizes.Length))
        Dim offset = 6 + 16 * sizes.Length
        For i = 0 To sizes.Length - 1
          Dim side = If(sizes(i) >= 256, CByte(0), CByte(sizes(i))) ' 0 means 256
          w.Write(side)
          w.Write(side)
          w.Write(CByte(0)) ' palette colours
          w.Write(CByte(0))
          w.Write(CUShort(1)) ' planes
          w.Write(CUShort(32)) ' bits per pixel
          w.Write(images(i).Length)
          w.Write(offset)
          offset += images(i).Length
        Next
        For Each image In images
          w.Write(image)
        Next
      End Using
    End Using
  End Sub

End Module
