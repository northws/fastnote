using System.IO;
using System.Text.Json;
using FastNote.Models;

namespace FastNote.Services;

public static class NoteFileService
{
    public static void Save(string filePath, FnbNoteSnapshot snapshot)
    {
        var json = JsonSerializer.Serialize(snapshot, new JsonSerializerOptions
        {
            WriteIndented = true
        });

        File.WriteAllText(filePath, json);
    }

    public static FnbNoteSnapshot Load(string filePath)
    {
        var json = File.ReadAllText(filePath);
        return JsonSerializer.Deserialize<FnbNoteSnapshot>(json)
            ?? new FnbNoteSnapshot();
    }
}
