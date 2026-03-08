using System;
using System.Collections.Generic;
using System.Linq;
using FastNote.Models;

namespace FastNote.Services;

public static class SearchService
{
    public static IEnumerable<SearchResult> SearchText(
        IEnumerable<NoteDocument> notes,
        Func<Guid, string> pageTextResolver,
        string keyword)
    {
        if (string.IsNullOrWhiteSpace(keyword))
        {
            return [];
        }

        var term = keyword.Trim();
        var results = new List<SearchResult>();

        foreach (var note in notes)
        {
            for (var i = 0; i < note.Pages.Count; i++)
            {
                var page = note.Pages[i];
                var text = pageTextResolver(page.Id);
                if (text.Contains(term, StringComparison.OrdinalIgnoreCase))
                {
                    var index = text.IndexOf(term, StringComparison.OrdinalIgnoreCase);
                    var start = Math.Max(0, index - 18);
                    var length = Math.Min(text.Length - start, term.Length + 36);
                    var snippet = text.Substring(start, length).Replace(Environment.NewLine, " ");
                    results.Add(new SearchResult(note.Title, $"Page {i + 1}", snippet));
                }
            }
        }

        return results;
    }

    public static IEnumerable<SearchResult> SearchHandwritingOcrPlaceholder(string keyword)
    {
        return
        [
            new SearchResult(
                "OCR Pipeline",
                "N/A",
                $"已预留手写 OCR 接口。当前关键字: {keyword}")
        ];
    }

    public static IEnumerable<SearchResult> SearchPdfTextPlaceholder(string keyword)
    {
        return
        [
            new SearchResult(
                "PDF Indexer",
                "N/A",
                $"已预留 PDF 文本索引接口。当前关键字: {keyword}")
        ];
    }
}
