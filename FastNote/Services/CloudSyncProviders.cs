using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using FastNote.Models;

namespace FastNote.Services;

public sealed class LocalSnapshotSyncProvider : ICloudSyncProvider
{
    private readonly string _snapshotDirectory;

    public LocalSnapshotSyncProvider(string snapshotDirectory)
    {
        _snapshotDirectory = snapshotDirectory;
    }

    public string Name => "Local Snapshot";

    public bool IsConfigured() => true;

    public void Sync(NoteDocument noteDocument)
    {
        Directory.CreateDirectory(_snapshotDirectory);

        var filePath = Path.Combine(_snapshotDirectory, $"{noteDocument.Id}.json");
        var snapshot = JsonSerializer.Serialize(new
        {
            noteDocument.Id,
            noteDocument.Title,
            noteDocument.LastUpdated,
            PageCount = noteDocument.Pages.Count,
            noteDocument.AudioFilePath,
            StrokeMappings = noteDocument.StrokeAudioMap
        }, new JsonSerializerOptions { WriteIndented = true });

        File.WriteAllText(filePath, snapshot);
    }
}

public sealed class StubCloudSyncProvider : ICloudSyncProvider
{
    public StubCloudSyncProvider(string name)
    {
        Name = name;
    }

    public string Name { get; }

    public bool IsConfigured() => false;

    public void Sync(NoteDocument noteDocument)
    {
        _ = noteDocument;
        throw new NotSupportedException($"{Name} sync adapter is a placeholder in this MVP build.");
    }
}
