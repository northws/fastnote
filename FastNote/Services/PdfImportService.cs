using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using FastNote.Models;

namespace FastNote.Services;

public static partial class PdfImportService
{
    public static IReadOnlyList<NotePageModel> ImportAsLinkedPages(string pdfPath)
    {
        if (!File.Exists(pdfPath))
        {
            throw new FileNotFoundException("PDF file not found.", pdfPath);
        }

        var count = Math.Clamp(EstimatePageCount(pdfPath), 1, 500);
        var pages = new List<NotePageModel>(count);

        for (var i = 0; i < count; i++)
        {
            pages.Add(new NotePageModel
            {
                Template = PaperTemplate.Plain,
                LinkedPdfPath = pdfPath,
                LinkedPdfPageIndex = i
            });
        }

        return pages;
    }

    public static int EstimatePageCount(string pdfPath)
    {
        var bytes = File.ReadAllBytes(pdfPath);

        var ascii = Encoding.ASCII.GetString(bytes);
        var pageTokenCount = PageTokenRegex().Matches(ascii).Count;
        if (pageTokenCount > 0)
        {
            return pageTokenCount;
        }

        var maxCount = 0;
        var countMatches = CountRegex().Matches(ascii);
        foreach (Match match in countMatches)
        {
            if (!int.TryParse(match.Groups[1].Value, out var value))
            {
                continue;
            }

            if (value > maxCount)
            {
                maxCount = value;
            }
        }

        return Math.Max(1, maxCount);
    }

    public static ImageSource CreatePagePreview(string pdfPath, int pageIndex)
    {
        var bitmap = TryRenderPageWithPdftoppm(pdfPath, pageIndex);
        return bitmap ?? CreatePreviewPlaceholder(pdfPath, pageIndex);
    }

    private static BitmapImage? TryRenderPageWithPdftoppm(string pdfPath, int pageIndex)
    {
        try
        {
            var cacheRoot = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "FastNote",
                "pdf-cache");

            Directory.CreateDirectory(cacheRoot);
            var key = BuildCacheKey(pdfPath);
            var docDir = Path.Combine(cacheRoot, key);
            Directory.CreateDirectory(docDir);

            var pageNumber = pageIndex + 1;
            var outputPrefix = Path.Combine(docDir, $"page-{pageNumber}");
            var outputPng = outputPrefix + ".png";

            if (!File.Exists(outputPng))
            {
                var psi = new ProcessStartInfo
                {
                    FileName = "pdftoppm",
                    Arguments = string.Create(CultureInfo.InvariantCulture,
                        $"-f {pageNumber} -singlefile -png -r 144 \"{pdfPath}\" \"{outputPrefix}\""),
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardError = true,
                    RedirectStandardOutput = true
                };

                using var process = Process.Start(psi);
                if (process is null)
                {
                    return null;
                }

                process.WaitForExit(12000);
                if (process.ExitCode != 0 || !File.Exists(outputPng))
                {
                    return null;
                }
            }

            var image = new BitmapImage();
            image.BeginInit();
            image.UriSource = new Uri(outputPng, UriKind.Absolute);
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.EndInit();
            image.Freeze();
            return image;
        }
        catch
        {
            return null;
        }
    }

    private static string BuildCacheKey(string pdfPath)
    {
        var stamp = File.GetLastWriteTimeUtc(pdfPath).Ticks;
        var raw = Encoding.UTF8.GetBytes($"{pdfPath}|{stamp}");
        return Convert.ToHexString(SHA256.HashData(raw));
    }

    public static ImageSource CreatePreviewPlaceholder(string pdfPath, int pageIndex)
    {
        const int width = 1080;
        const int height = 1520;

        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(241, 246, 255)), null, new Rect(0, 0, width, height));
            dc.DrawRectangle(Brushes.White, new Pen(new SolidColorBrush(Color.FromRgb(206, 219, 238)), 3), new Rect(58, 58, width - 116, height - 116));
            dc.DrawLine(new Pen(new SolidColorBrush(Color.FromRgb(221, 231, 246)), 1), new Point(86, 180), new Point(width - 86, 180));
            dc.DrawLine(new Pen(new SolidColorBrush(Color.FromRgb(221, 231, 246)), 1), new Point(86, 240), new Point(width - 86, 240));
            dc.DrawLine(new Pen(new SolidColorBrush(Color.FromRgb(221, 231, 246)), 1), new Point(86, 300), new Point(width - 86, 300));

            var nameText = new FormattedText(
                Path.GetFileName(pdfPath),
                CultureInfo.GetCultureInfo("zh-CN"),
                FlowDirection.LeftToRight,
                new Typeface("Segoe UI Semibold"),
                32,
                new SolidColorBrush(Color.FromRgb(42, 60, 86)),
                1.25);

            var pageText = new FormattedText(
                $"PDF 页面 {pageIndex + 1}",
                CultureInfo.GetCultureInfo("zh-CN"),
                FlowDirection.LeftToRight,
                new Typeface("Segoe UI"),
                26,
                new SolidColorBrush(Color.FromRgb(92, 112, 138)),
                1.25);

            dc.DrawText(nameText, new Point(88, 92));
            dc.DrawText(pageText, new Point(88, 132));
        }

        var bitmap = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        bitmap.Freeze();
        return bitmap;
    }

    [GeneratedRegex(@"/Type\s*/Page\b", RegexOptions.Compiled)]
    private static partial Regex PageTokenRegex();

    [GeneratedRegex(@"/Count\s+(\d+)", RegexOptions.Compiled)]
    private static partial Regex CountRegex();
}
