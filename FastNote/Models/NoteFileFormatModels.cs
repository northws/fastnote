using System;
using System.Collections.Generic;

namespace FastNote.Models;

public sealed class FnbNoteSnapshot
{
    public int FormatVersion { get; set; } = 1;

    public string Title { get; set; } = string.Empty;

    public DateTimeOffset SavedAt { get; set; } = DateTimeOffset.Now;

    public string? AudioFilePath { get; set; }

    public Dictionary<string, double> StrokeAudioMapSeconds { get; set; } = [];

    public List<FnbPageSnapshot> Pages { get; set; } = [];
}

public sealed class FnbPageSnapshot
{
    public string Template { get; set; } = nameof(PaperTemplate.Grid);

    public string? LinkedPdfPath { get; set; }

    public int? LinkedPdfPageIndex { get; set; }

    public string InkIsfBase64 { get; set; } = string.Empty;

    public List<FnbElementSnapshot> Elements { get; set; } = [];
}

public sealed class FnbElementSnapshot
{
    public string Kind { get; set; } = string.Empty;

    public double Left { get; set; }

    public double Top { get; set; }

    public double Width { get; set; }

    public double Height { get; set; }

    public int ZIndex { get; set; }

    public double Rotation { get; set; }

    public string? Text { get; set; }

    public string? RichTextXaml { get; set; }

    public string? ImagePngBase64 { get; set; }
}
