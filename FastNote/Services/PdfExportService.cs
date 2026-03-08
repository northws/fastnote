using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace FastNote.Services;

public static class PdfExportService
{
    public static void ExportPagesToPdf(string filePath, IReadOnlyList<FrameworkElement> pageVisuals)
    {
        if (pageVisuals.Count == 0)
        {
            throw new InvalidOperationException("No pages to export.");
        }

        var pages = pageVisuals.Select(RenderPage).ToArray();
        WritePdf(filePath, pages);
    }

    private static RenderedPage RenderPage(FrameworkElement visual)
    {
        visual.UpdateLayout();

        var width = Math.Max(1, visual.ActualWidth);
        var height = Math.Max(1, visual.ActualHeight);

        if (width < 2 || height < 2)
        {
            width = visual.Width > 0 ? visual.Width : 1200;
            height = visual.Height > 0 ? visual.Height : 1600;
            visual.Measure(new Size(width, height));
            visual.Arrange(new Rect(0, 0, width, height));
            visual.UpdateLayout();
        }

        var pixelWidth = Math.Max(1, (int)Math.Round(width));
        var pixelHeight = Math.Max(1, (int)Math.Round(height));

        var bitmap = new RenderTargetBitmap(pixelWidth, pixelHeight, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(visual);

        var encoder = new JpegBitmapEncoder
        {
            QualityLevel = 92
        };
        encoder.Frames.Add(BitmapFrame.Create(bitmap));

        using var stream = new MemoryStream();
        encoder.Save(stream);

        return new RenderedPage(pixelWidth, pixelHeight, stream.ToArray());
    }

    private static void WritePdf(string filePath, IReadOnlyList<RenderedPage> pages)
    {
        var objectCount = 2 + pages.Count * 3;
        var firstPageObject = 3;
        var firstContentObject = firstPageObject + pages.Count;
        var firstImageObject = firstContentObject + pages.Count;

        using var file = new FileStream(filePath, FileMode.Create, FileAccess.Write, FileShare.None);
        using var writer = new BinaryWriter(file, Encoding.ASCII, leaveOpen: false);

        var offsets = new long[objectCount + 1];

        WriteAscii(writer, "%PDF-1.4\n");

        offsets[1] = file.Position;
        WriteObject(writer, 1, "<< /Type /Catalog /Pages 2 0 R >>");

        var pageRefs = string.Join(" ", Enumerable.Range(0, pages.Count).Select(i => $"{firstPageObject + i} 0 R"));
        offsets[2] = file.Position;
        WriteObject(writer, 2, $"<< /Type /Pages /Count {pages.Count} /Kids [{pageRefs}] >>");

        for (var i = 0; i < pages.Count; i++)
        {
            var pageObject = firstPageObject + i;
            var contentObject = firstContentObject + i;
            var imageObject = firstImageObject + i;

            var page = pages[i];
            offsets[pageObject] = file.Position;
            var pageDictionary = string.Create(CultureInfo.InvariantCulture,
                $"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 {page.Width} {page.Height}] /Resources << /XObject << /Im{i + 1} {imageObject} 0 R >> >> /Contents {contentObject} 0 R >>");

            WriteObject(writer, pageObject, pageDictionary);
        }

        for (var i = 0; i < pages.Count; i++)
        {
            var page = pages[i];
            var contentObject = firstContentObject + i;
            var content = Encoding.ASCII.GetBytes(string.Create(CultureInfo.InvariantCulture,
                $"q {page.Width} 0 0 {page.Height} 0 0 cm /Im{i + 1} Do Q"));

            offsets[contentObject] = file.Position;
            WriteStreamObject(writer, contentObject, $"<< /Length {content.Length} >>", content);
        }

        for (var i = 0; i < pages.Count; i++)
        {
            var page = pages[i];
            var imageObject = firstImageObject + i;
            offsets[imageObject] = file.Position;

            var dict = string.Create(CultureInfo.InvariantCulture,
                $"<< /Type /XObject /Subtype /Image /Width {page.Width} /Height {page.Height} /ColorSpace /DeviceRGB /BitsPerComponent 8 /Filter /DCTDecode /Length {page.ImageJpeg.Length} >>");
            WriteStreamObject(writer, imageObject, dict, page.ImageJpeg);
        }

        var xrefPosition = file.Position;
        WriteAscii(writer, $"xref\n0 {objectCount + 1}\n");
        WriteAscii(writer, "0000000000 65535 f \n");

        for (var i = 1; i <= objectCount; i++)
        {
            WriteAscii(writer, $"{offsets[i]:D10} 00000 n \n");
        }

        WriteAscii(writer, $"trailer\n<< /Size {objectCount + 1} /Root 1 0 R >>\nstartxref\n{xrefPosition}\n%%EOF");
    }

    private static void WriteObject(BinaryWriter writer, int id, string dictionary)
    {
        WriteAscii(writer, $"{id} 0 obj\n{dictionary}\nendobj\n");
    }

    private static void WriteStreamObject(BinaryWriter writer, int id, string dictionary, byte[] streamBytes)
    {
        WriteAscii(writer, $"{id} 0 obj\n{dictionary}\nstream\n");
        writer.Write(streamBytes);
        WriteAscii(writer, "\nendstream\nendobj\n");
    }

    private static void WriteAscii(BinaryWriter writer, string text)
    {
        writer.Write(Encoding.ASCII.GetBytes(text));
    }

    private sealed record RenderedPage(int Width, int Height, byte[] ImageJpeg);
}
