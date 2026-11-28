Imports System.IO
Imports System.Text
Imports System.Text.Json

Namespace RhythmMachine

  ''' <summary>One instrument of one pattern: "1001..." for the steps that are on, and every step's velocity.</summary>
  Public Class TrackState
    Public Property Steps As String = ""
    Public Property Velocity As List(Of Integer) = New List(Of Integer)
  End Class

  Public Class PatternState
    Public Property Tracks As List(Of TrackState) = New List(Of TrackState)
  End Class

  Public Class WindowState
    Public Property X As Integer
    Public Property Y As Integer
    Public Property Width As Integer
    Public Property Height As Integer
    Public Property Maximized As Boolean
  End Class

  ''' <summary>Everything that is remembered between runs.</summary>
  Public Class SessionData
    Public Property Bpm As Integer = 120
    Public Property Volume As Integer = 80
    Public Property Shuffle As Boolean
    Public Property CurrentPattern As Integer
    Public Property Muted As List(Of Boolean) = New List(Of Boolean)
    Public Property Solo As List(Of Boolean) = New List(Of Boolean)
    Public Property Patterns As List(Of PatternState) = New List(Of PatternState)
    Public Property Window As WindowState
  End Class

  ''' <summary>
  ''' Reads and writes the session file (in the user's application-data folder). The JSON is written and read by
  ''' hand, without reflection, so the program stays compatible with trimming and Native AOT.
  ''' </summary>
  Public Module SessionStore

    Public ReadOnly Property FilePath As String
      Get
        Dim dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "RhythmMachine")
        Return Path.Combine(dir, "session.json")
      End Get
    End Property

    ''' <summary>Loads the saved session, or Nothing if there is none or it can't be read.</summary>
    Public Function Load() As SessionData
      Try
        If Not File.Exists(FilePath) Then Return Nothing
        Return FromJson(File.ReadAllText(FilePath))
      Catch ex As Exception
        Return Nothing ' a damaged file must never stop the program from starting
      End Try
    End Function

    Public Function ToJson(data As SessionData) As String
      Using stream As New MemoryStream
        Using w As New Utf8JsonWriter(stream, New JsonWriterOptions With {.Indented = True})
          w.WriteStartObject()
          w.WriteNumber("Bpm", data.Bpm)
          w.WriteNumber("Volume", data.Volume)
          w.WriteBoolean("Shuffle", data.Shuffle)
          w.WriteNumber("CurrentPattern", data.CurrentPattern)
          WriteBools(w, "Muted", data.Muted)
          WriteBools(w, "Solo", data.Solo)
          w.WriteStartArray("Patterns")
          For Each pattern In data.Patterns
            w.WriteStartObject()
            w.WriteStartArray("Tracks")
            For Each t In pattern.Tracks
              w.WriteStartObject()
              w.WriteString("Steps", t.Steps)
              w.WriteStartArray("Velocity")
              For Each v In t.Velocity
                w.WriteNumberValue(v)
              Next
              w.WriteEndArray()
              w.WriteEndObject()
            Next
            w.WriteEndArray()
            w.WriteEndObject()
          Next
          w.WriteEndArray()
          If data.Window IsNot Nothing Then
            w.WriteStartObject("Window")
            w.WriteNumber("X", data.Window.X)
            w.WriteNumber("Y", data.Window.Y)
            w.WriteNumber("Width", data.Window.Width)
            w.WriteNumber("Height", data.Window.Height)
            w.WriteBoolean("Maximized", data.Window.Maximized)
            w.WriteEndObject()
          End If
          w.WriteEndObject()
        End Using
        Return Encoding.UTF8.GetString(stream.ToArray())
      End Using
    End Function

    Private Sub WriteBools(w As Utf8JsonWriter, name As String, values As List(Of Boolean))
      w.WriteStartArray(name)
      For Each v In values
        w.WriteBooleanValue(v)
      Next
      w.WriteEndArray()
    End Sub

    Private Function FromJson(json As String) As SessionData
      Using doc = JsonDocument.Parse(json)
        Dim root = doc.RootElement
        Dim d As New SessionData
        d.Bpm = IntOf(root, "Bpm", d.Bpm)
        d.Volume = IntOf(root, "Volume", d.Volume)
        d.Shuffle = BoolOf(root, "Shuffle", False)
        d.CurrentPattern = IntOf(root, "CurrentPattern", 0)
        d.Muted = BoolsOf(root, "Muted")
        d.Solo = BoolsOf(root, "Solo")

        Dim patterns As JsonElement
        If root.TryGetProperty("Patterns", patterns) AndAlso patterns.ValueKind = JsonValueKind.Array Then
          For Each pe In patterns.EnumerateArray()
            Dim ps As New PatternState
            Dim tracks As JsonElement
            If pe.TryGetProperty("Tracks", tracks) AndAlso tracks.ValueKind = JsonValueKind.Array Then
              For Each te In tracks.EnumerateArray()
                Dim ts As New TrackState
                Dim steps As JsonElement
                If te.TryGetProperty("Steps", steps) AndAlso steps.ValueKind = JsonValueKind.String Then ts.Steps = steps.GetString()
                Dim vel As JsonElement
                If te.TryGetProperty("Velocity", vel) AndAlso vel.ValueKind = JsonValueKind.Array Then
                  For Each ve In vel.EnumerateArray()
                    If ve.ValueKind = JsonValueKind.Number Then ts.Velocity.Add(ve.GetInt32())
                  Next
                End If
                ps.Tracks.Add(ts)
              Next
            End If
            d.Patterns.Add(ps)
          Next
        End If

        Dim win As JsonElement
        If root.TryGetProperty("Window", win) AndAlso win.ValueKind = JsonValueKind.Object Then
          d.Window = New WindowState With {
            .X = IntOf(win, "X", 0), .Y = IntOf(win, "Y", 0),
            .Width = IntOf(win, "Width", 0), .Height = IntOf(win, "Height", 0),
            .Maximized = BoolOf(win, "Maximized", False)}
        End If
        Return d
      End Using
    End Function

    Private Function IntOf(e As JsonElement, name As String, fallback As Integer) As Integer
      Dim v As JsonElement
      If e.TryGetProperty(name, v) AndAlso v.ValueKind = JsonValueKind.Number Then Return v.GetInt32()
      Return fallback
    End Function

    Private Function BoolOf(e As JsonElement, name As String, fallback As Boolean) As Boolean
      Dim v As JsonElement
      If e.TryGetProperty(name, v) Then
        If v.ValueKind = JsonValueKind.True Then Return True
        If v.ValueKind = JsonValueKind.False Then Return False
      End If
      Return fallback
    End Function

    Private Function BoolsOf(e As JsonElement, name As String) As List(Of Boolean)
      Dim list As New List(Of Boolean)
      Dim v As JsonElement
      If e.TryGetProperty(name, v) AndAlso v.ValueKind = JsonValueKind.Array Then
        For Each item In v.EnumerateArray()
          list.Add(item.ValueKind = JsonValueKind.True)
        Next
      End If
      Return list
    End Function

    ''' <summary>Writes the session; the file is replaced in one step so a crash can't leave half a file.</summary>
    Public Sub Save(json As String)
      Try
        Dim path = FilePath
        Directory.CreateDirectory(IO.Path.GetDirectoryName(path))
        Dim temp = path & ".tmp"
        File.WriteAllText(temp, json)
        File.Move(temp, path, True)
      Catch ex As Exception
        ' not being able to save (read-only profile, full disk) is not worth interrupting the user for
      End Try
    End Sub

  End Module

End Namespace
