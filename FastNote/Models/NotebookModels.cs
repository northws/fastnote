using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace FastNote.Models;

public enum InkTool
{
    Pen,
    Highlighter,
    StrokeEraser,
    PixelEraser,
    Lasso,
    Pan
}

public enum PaperTemplate
{
    Plain,
    Grid,
    Ruled,
    Cornell
}

public sealed class Divider
{
    public string Name { get; set; } = string.Empty;

    public ObservableCollection<Subject> Subjects { get; } = [];

    public override string ToString() => Name;
}

public sealed class Subject
{
    public string Name { get; set; } = string.Empty;

    public ObservableCollection<NoteDocument> Notes { get; } = [];

    public override string ToString() => Name;
}

public sealed class NoteDocument
{
    public string Title { get; set; } = string.Empty;

    public Guid Id { get; } = Guid.NewGuid();

    public ObservableCollection<NotePageModel> Pages { get; } = [];

    public Dictionary<Guid, TimeSpan> StrokeAudioMap { get; } = [];

    public string? AudioFilePath { get; set; }

    public DateTimeOffset LastUpdated { get; set; } = DateTimeOffset.Now;

    public override string ToString() => Title;
}

public sealed class NotePageModel
{
    public Guid Id { get; } = Guid.NewGuid();

    public PaperTemplate Template { get; set; } = PaperTemplate.Grid;

    public string? LinkedPdfPath { get; set; }

    public int? LinkedPdfPageIndex { get; set; }

    public byte[] InkData { get; set; } = [];

    public List<FnbElementSnapshot> Elements { get; set; } = [];

    public List<WebClip> WebClips { get; } = [];
}

public sealed class WebClip
{
    public string SourceUrl { get; init; } = string.Empty;

    public string Caption { get; init; } = string.Empty;
}

public sealed record SearchResult(string NoteTitle, string PageLabel, string Snippet);

public interface ICloudSyncProvider
{
    string Name { get; }

    bool IsConfigured();

    void Sync(NoteDocument noteDocument);
}
