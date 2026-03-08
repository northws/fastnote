using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Ink;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using FastNote.Models;
using FastNote.Services;

namespace FastNote.Controls;

public partial class NotePageControl : UserControl
{
    public static readonly Guid StrokeIdPropertyKey = Guid.Parse("39BFE141-BC8A-4AC3-B54B-F3A0CF8FC8F2");

    private readonly InkShapeService _shapeService = new();
    private InkTool _currentTool = InkTool.Pen;
    private Color _penColor = Colors.Black;
    private Color _highlighterColor = Color.FromArgb(128, 253, 227, 96);
    private double _penThickness = 2.2;
    private double _highlighterThickness = 14;
    private FrameworkElement? _draftElement;
    private Border? _draftShell;

    public NotePageControl()
    {
        InitializeComponent();
        ConfigureInking();
    }

    public event EventHandler<StrokeTimestampEventArgs>? StrokeCreated;

    public event EventHandler<Guid>? StrokeTapped;

    public event EventHandler? SelectionChangedByUser;

    public NotePageModel? Model { get; private set; }

    public bool AutoShapeEnabled { get; set; } = true;

    public InkCanvas InkCanvas => InkSurface;

    public void BindModel(NotePageModel model)
    {
        Model = model;
        ApplyPaperTemplate(model.Template);
    }

    public void ApplyPaperTemplate(PaperTemplate template)
    {
        if (Model is not null)
        {
            Model.Template = template;
        }

        PaperBackgroundLayer.Fill = PaperBackgroundService.Create(template);
        InkSurface.Background = Brushes.Transparent;
    }

    public void SetTool(InkTool tool)
    {
        _currentTool = tool;

        InkSurface.EditingMode = tool switch
        {
            InkTool.Pen => InkCanvasEditingMode.Ink,
            InkTool.Highlighter => InkCanvasEditingMode.Ink,
            InkTool.StrokeEraser => InkCanvasEditingMode.EraseByStroke,
            InkTool.PixelEraser => InkCanvasEditingMode.EraseByPoint,
            InkTool.Lasso => InkCanvasEditingMode.Select,
            InkTool.Pan => InkCanvasEditingMode.None,
            _ => InkCanvasEditingMode.Ink
        };

        UpdateDrawingAttributes();
    }

    public void SetPenColor(Color color)
    {
        _penColor = color;
        UpdateDrawingAttributes();
    }

    public void SetHighlighterColor(Color color)
    {
        _highlighterColor = Color.FromArgb(128, color.R, color.G, color.B);
        UpdateDrawingAttributes();
    }

    public void SetPenThickness(double thickness)
    {
        _penThickness = Math.Clamp(thickness, 1, 12);
        UpdateDrawingAttributes();
    }

    public void SetHighlighterThickness(double thickness)
    {
        _highlighterThickness = Math.Clamp(thickness, 6, 36);
        UpdateDrawingAttributes();
    }

    public void AddTextBox(Point? position = null)
    {
        var editor = new RichTextBox
        {
            Width = 360,
            Height = 180,
            Background = new SolidColorBrush(Color.FromArgb(236, 255, 255, 255)),
            BorderBrush = new SolidColorBrush(Color.FromRgb(144, 165, 188)),
            BorderThickness = new Thickness(1.2),
            Padding = new Thickness(10),
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            FontFamily = new FontFamily("Segoe UI"),
            FontSize = 18,
            AcceptsTab = true,
            IsDocumentEnabled = true
        };

        BeginDraftPlacement(editor, position ?? new Point(120, 120), "文本框");
        editor.Focus();
    }

    public void AddStickyNote(Point? position = null)
    {
        var sticky = new TextBox
        {
            Width = 220,
            Height = 180,
            Background = new SolidColorBrush(Color.FromRgb(254, 249, 181)),
            BorderBrush = new SolidColorBrush(Color.FromRgb(233, 220, 117)),
            BorderThickness = new Thickness(1),
            FontSize = 16,
            FontFamily = new FontFamily("Segoe UI"),
            TextWrapping = TextWrapping.Wrap,
            AcceptsReturn = true,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Padding = new Thickness(10),
            Text = "新便签"
        };

        BeginDraftPlacement(sticky, position ?? new Point(160, 180), "便签");
        sticky.Focus();
    }

    public void AddImage(string imagePath, Point? position = null)
    {
        if (!File.Exists(imagePath))
        {
            return;
        }

        var bitmap = new BitmapImage();
        bitmap.BeginInit();
        bitmap.UriSource = new Uri(imagePath, UriKind.Absolute);
        bitmap.CacheOption = BitmapCacheOption.OnLoad;
        bitmap.EndInit();
        bitmap.Freeze();

        var image = new Image
        {
            Source = bitmap,
            Width = Math.Min(420, bitmap.PixelWidth),
            Height = Math.Min(280, bitmap.PixelHeight),
            Stretch = Stretch.Uniform
        };

        var frame = new Border
        {
            BorderBrush = new SolidColorBrush(Color.FromRgb(72, 94, 118)),
            BorderThickness = new Thickness(1),
            Background = Brushes.White,
            Child = image,
            Padding = new Thickness(6),
            Tag = "image"
        };

        AttachImageRotation(frame);
        AddCanvasElement(frame, position ?? new Point(210, 260));
    }

    public void AddWebClip(string screenshotPath, string sourceUrl)
    {
        AddImage(screenshotPath, new Point(220, 230));
        if (Model is not null)
        {
            Model.WebClips.Add(new WebClip
            {
                SourceUrl = sourceUrl,
                Caption = Path.GetFileName(screenshotPath)
            });
        }
    }

    public void SetPdfContext(string pdfPath, int pageIndex, ImageSource? preview = null)
    {
        PdfBanner.Visibility = Visibility.Visible;
        PdfBannerText.Text = $"PDF 批注: {Path.GetFileName(pdfPath)} · Page {pageIndex + 1}";

        if (preview is null)
        {
            PdfBackgroundImage.Source = null;
            PdfBackgroundImage.Visibility = Visibility.Collapsed;
            PaperBackgroundLayer.Opacity = 1;
            return;
        }

        PdfBackgroundImage.Source = preview;
        PdfBackgroundImage.Visibility = Visibility.Visible;
        PaperBackgroundLayer.Opacity = 0.12;
    }

    public void ChangeSelectionColor(Color color)
    {
        foreach (var stroke in InkSurface.GetSelectedStrokes())
        {
            stroke.DrawingAttributes.Color = color;
        }
    }

    public bool ConvertSelectionToText()
    {
        var strokes = InkSurface.GetSelectedStrokes();
        if (strokes.Count == 0)
        {
            return false;
        }

        var bounds = strokes.GetBounds();
        foreach (var stroke in strokes)
        {
            InkSurface.Strokes.Remove(stroke);
        }

        var textBox = new TextBox
        {
            Width = Math.Max(180, bounds.Width + 24),
            Height = Math.Max(70, bounds.Height + 20),
            Background = new SolidColorBrush(Color.FromArgb(236, 255, 255, 255)),
            BorderBrush = new SolidColorBrush(Color.FromRgb(123, 148, 181)),
            BorderThickness = new Thickness(1),
            FontSize = 16,
            FontFamily = new FontFamily("Segoe UI"),
            TextWrapping = TextWrapping.Wrap,
            AcceptsReturn = true,
            Text = "[手写转文本占位] 可在此编辑结果"
        };

        AddCanvasElement(textBox, new Point(bounds.Left, bounds.Top));
        return true;
    }

    public void BringSelectionToFront()
    {
        foreach (var element in InkSurface.GetSelectedElements())
        {
            var maxZ = InkSurface.Children.OfType<UIElement>()
                .Select(Panel.GetZIndex)
                .DefaultIfEmpty(0)
                .Max();

            Panel.SetZIndex(element, maxZ + 1);
        }
    }

    public void SendSelectionToBack()
    {
        foreach (var element in InkSurface.GetSelectedElements())
        {
            var minZ = InkSurface.Children.OfType<UIElement>()
                .Select(Panel.GetZIndex)
                .DefaultIfEmpty(0)
                .Min();

            Panel.SetZIndex(element, minZ - 1);
        }
    }

    public string ExtractTypedText()
    {
        var richText = InkSurface.Children
            .OfType<RichTextBox>()
            .Select(box => new TextRange(box.Document.ContentStart, box.Document.ContentEnd).Text.Trim());

        var sticky = InkSurface.Children
            .OfType<TextBox>()
            .Select(box => box.Text.Trim());

        return string.Join(Environment.NewLine, richText.Concat(sticky).Where(text => !string.IsNullOrWhiteSpace(text)));
    }

    public void ClearPageContent()
    {
        CancelDraftPlacement();
        InkSurface.Strokes.Clear();
        InkSurface.Children.Clear();
        PdfBackgroundImage.Source = null;
        PdfBackgroundImage.Visibility = Visibility.Collapsed;
        PdfBanner.Visibility = Visibility.Collapsed;
        PaperBackgroundLayer.Opacity = 1;
    }

    public byte[] ExportInkData()
    {
        using var stream = new MemoryStream();
        InkSurface.Strokes.Save(stream);
        return stream.ToArray();
    }

    public void ImportInkData(byte[] inkData)
    {
        if (inkData.Length == 0)
        {
            return;
        }

        using var stream = new MemoryStream(inkData);
        InkSurface.Strokes = new StrokeCollection(stream);
    }

    public IReadOnlyList<FnbElementSnapshot> ExportElements()
    {
        var elements = new List<FnbElementSnapshot>();

        foreach (var element in InkSurface.Children.OfType<FrameworkElement>())
        {
            var left = InkCanvas.GetLeft(element);
            var top = InkCanvas.GetTop(element);

            if (double.IsNaN(left))
            {
                left = 0;
            }

            if (double.IsNaN(top))
            {
                top = 0;
            }

            var width = element.Width > 0 ? element.Width : element.ActualWidth;
            var height = element.Height > 0 ? element.Height : element.ActualHeight;
            var zIndex = Panel.GetZIndex(element);
            var rotation = element.RenderTransform as RotateTransform;

            if (element is RichTextBox richTextBox)
            {
                elements.Add(new FnbElementSnapshot
                {
                    Kind = "richtext",
                    Left = left,
                    Top = top,
                    Width = width,
                    Height = height,
                    ZIndex = zIndex,
                    Rotation = rotation?.Angle ?? 0,
                    RichTextXaml = XamlWriter.Save(richTextBox.Document)
                });

                continue;
            }

            if (element is TextBox textBox)
            {
                elements.Add(new FnbElementSnapshot
                {
                    Kind = "textbox",
                    Left = left,
                    Top = top,
                    Width = width,
                    Height = height,
                    ZIndex = zIndex,
                    Rotation = rotation?.Angle ?? 0,
                    Text = textBox.Text
                });

                continue;
            }

            if (element is Border { Tag: "image", Child: Image { Source: BitmapSource bitmapSource } })
            {
                using var imageBytes = new MemoryStream();
                var encoder = new PngBitmapEncoder();
                encoder.Frames.Add(BitmapFrame.Create(bitmapSource));
                encoder.Save(imageBytes);

                elements.Add(new FnbElementSnapshot
                {
                    Kind = "image",
                    Left = left,
                    Top = top,
                    Width = width,
                    Height = height,
                    ZIndex = zIndex,
                    Rotation = rotation?.Angle ?? 0,
                    ImagePngBase64 = Convert.ToBase64String(imageBytes.ToArray())
                });
            }
        }

        return elements;
    }

    public void ImportElements(IEnumerable<FnbElementSnapshot> elements)
    {
        foreach (var element in elements)
        {
            switch (element.Kind)
            {
                case "richtext":
                    ImportRichTextElement(element);
                    break;
                case "textbox":
                    ImportTextBoxElement(element);
                    break;
                case "image":
                    ImportImageElement(element);
                    break;
            }
        }
    }

    public bool TryGetStrokeId(Stroke stroke, out Guid strokeId)
    {
        strokeId = Guid.Empty;
        if (!stroke.ContainsPropertyData(StrokeIdPropertyKey))
        {
            return false;
        }

        var data = stroke.GetPropertyData(StrokeIdPropertyKey);
        if (data is Guid guid)
        {
            strokeId = guid;
            return true;
        }

        if (Guid.TryParse(data.ToString(), out var parsed))
        {
            strokeId = parsed;
            return true;
        }

        return false;
    }

    public void SelectStroke(Guid strokeId)
    {
        var stroke = InkSurface.Strokes.FirstOrDefault(s => TryGetStrokeId(s, out var id) && id == strokeId);
        if (stroke is null)
        {
            return;
        }

        InkSurface.Select(new StrokeCollection { stroke });
    }

    private void ConfigureInking()
    {
        var attrs = new DrawingAttributes
        {
            Color = _penColor,
            IgnorePressure = false,
            FitToCurve = true,
            Width = _penThickness,
            Height = _penThickness,
            StylusTip = StylusTip.Ellipse,
            IsHighlighter = false
        };

        InkSurface.DefaultDrawingAttributes = attrs;
        InkSurface.PreviewStylusMove += (_, e) => UpdateStylusDynamics(e);
    }

    private void UpdateStylusDynamics(StylusEventArgs e)
    {
        if (_currentTool is not (InkTool.Pen or InkTool.Highlighter))
        {
            return;
        }

        var points = e.GetStylusPoints(InkSurface);
        if (points.Count == 0)
        {
            return;
        }

        var point = points[^1];

        var pressure = point.HasProperty(StylusPointProperties.NormalPressure)
            ? point.GetPropertyValue(StylusPointProperties.NormalPressure) / 1024.0
            : 1.0;

        var tiltFactor = 1.0;
        if (point.HasProperty(StylusPointProperties.XTiltOrientation) && point.HasProperty(StylusPointProperties.YTiltOrientation))
        {
            var tiltX = point.GetPropertyValue(StylusPointProperties.XTiltOrientation);
            var tiltY = point.GetPropertyValue(StylusPointProperties.YTiltOrientation);
            tiltFactor = 1 + (Math.Abs(tiltX) + Math.Abs(tiltY)) / 180.0;
        }

        var baseline = _currentTool == InkTool.Highlighter ? _highlighterThickness : _penThickness;
        var dynamicWidth = Math.Clamp(baseline * (0.6 + pressure * 0.9) * tiltFactor, 0.8, 48);

        InkSurface.DefaultDrawingAttributes.Width = dynamicWidth;
        InkSurface.DefaultDrawingAttributes.Height = dynamicWidth;
    }

    private void AddCanvasElement(FrameworkElement element, Point position)
    {
        InkSurface.Children.Add(element);
        InkCanvas.SetLeft(element, position.X);
        InkCanvas.SetTop(element, position.Y);
    }


    private void BeginDraftPlacement(FrameworkElement element, Point position, string title)
    {
        CancelDraftPlacement();

        _draftElement = element;
        _draftShell = CreateDraftShell(element, title);

        DraftOverlayCanvas.Children.Add(_draftShell);
        DraftOverlayCanvas.Visibility = Visibility.Visible;

        Canvas.SetLeft(_draftShell, position.X);
        Canvas.SetTop(_draftShell, position.Y);
    }

    private Border CreateDraftShell(FrameworkElement element, string title)
    {
        var shell = new Border
        {
            BorderBrush = new SolidColorBrush(Color.FromRgb(79, 124, 189)),
            BorderThickness = new Thickness(1.5),
            CornerRadius = new CornerRadius(14),
            Background = new SolidColorBrush(Color.FromArgb(245, 255, 255, 255))
        };

        var layout = new Grid();
        layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var header = new Grid
        {
            Background = new SolidColorBrush(Color.FromRgb(237, 245, 255)),
            Margin = new Thickness(0),
            Height = 40
        };
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var moveThumb = new Thumb
        {
            Cursor = Cursors.SizeAll,
            Background = Brushes.Transparent
        };
        moveThumb.DragDelta += DraftMoveThumb_DragDelta;
        header.Children.Add(moveThumb);

        var titleBlock = new TextBlock
        {
            Text = $"拖动并调整大小后确认 {title}",
            Margin = new Thickness(12, 0, 8, 0),
            VerticalAlignment = VerticalAlignment.Center,
            FontWeight = FontWeights.SemiBold,
            Foreground = new SolidColorBrush(Color.FromRgb(35, 65, 100))
        };
        header.Children.Add(titleBlock);

        var confirmButton = CreateDraftActionButton("确认", Color.FromRgb(36, 98, 194), Colors.White);
        confirmButton.Click += (_, _) => CommitDraftPlacement();
        Grid.SetColumn(confirmButton, 1);
        header.Children.Add(confirmButton);

        var cancelButton = CreateDraftActionButton("取消", Color.FromRgb(230, 237, 248), Color.FromRgb(52, 73, 95));
        cancelButton.Margin = new Thickness(6, 6, 8, 6);
        cancelButton.Click += (_, _) => CancelDraftPlacement();
        Grid.SetColumn(cancelButton, 2);
        header.Children.Add(cancelButton);

        var contentHost = new Grid
        {
            Margin = new Thickness(10, 10, 10, 10)
        };

        contentHost.Children.Add(element);

        var resizeThumb = new Thumb
        {
            Width = 18,
            Height = 18,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Bottom,
            Cursor = Cursors.SizeNWSE,
            Background = new SolidColorBrush(Color.FromRgb(79, 124, 189)),
            Opacity = 0.85,
            Margin = new Thickness(0, 0, 2, 2)
        };
        resizeThumb.DragDelta += DraftResizeThumb_DragDelta;
        contentHost.Children.Add(resizeThumb);

        Grid.SetRow(contentHost, 1);
        layout.Children.Add(header);
        layout.Children.Add(contentHost);

        shell.Child = layout;
        return shell;
    }

    private static Button CreateDraftActionButton(string label, Color background, Color foreground)
    {
        return new Button
        {
            Content = label,
            Margin = new Thickness(0, 6, 0, 6),
            Padding = new Thickness(10, 2, 10, 2),
            MinWidth = 56,
            Background = new SolidColorBrush(background),
            Foreground = new SolidColorBrush(foreground),
            BorderThickness = new Thickness(0),
            Cursor = Cursors.Hand
        };
    }

    private void DraftMoveThumb_DragDelta(object sender, DragDeltaEventArgs e)
    {
        if (_draftShell is null)
        {
            return;
        }

        var left = Canvas.GetLeft(_draftShell);
        var top = Canvas.GetTop(_draftShell);

        if (double.IsNaN(left))
        {
            left = 0;
        }

        if (double.IsNaN(top))
        {
            top = 0;
        }

        Canvas.SetLeft(_draftShell, Math.Max(0, left + e.HorizontalChange));
        Canvas.SetTop(_draftShell, Math.Max(0, top + e.VerticalChange));
    }

    private void DraftResizeThumb_DragDelta(object sender, DragDeltaEventArgs e)
    {
        if (_draftElement is null)
        {
            return;
        }

        var currentWidth = _draftElement.Width > 0 ? _draftElement.Width : _draftElement.ActualWidth;
        var currentHeight = _draftElement.Height > 0 ? _draftElement.Height : _draftElement.ActualHeight;
        var minWidth = _draftElement is RichTextBox ? 220 : 180;
        var minHeight = _draftElement is RichTextBox ? 120 : 110;

        _draftElement.Width = Math.Max(minWidth, currentWidth + e.HorizontalChange);
        _draftElement.Height = Math.Max(minHeight, currentHeight + e.VerticalChange);
        _draftShell?.InvalidateMeasure();
    }

    private void CommitDraftPlacement()
    {
        if (_draftElement is null || _draftShell is null)
        {
            return;
        }

        var left = Canvas.GetLeft(_draftShell);
        var top = Canvas.GetTop(_draftShell);
        if (double.IsNaN(left))
        {
            left = 0;
        }

        if (double.IsNaN(top))
        {
            top = 0;
        }

        DetachDraftElement();
        DraftOverlayCanvas.Children.Remove(_draftShell);
        DraftOverlayCanvas.Visibility = Visibility.Collapsed;

        var element = _draftElement;
        _draftElement = null;
        _draftShell = null;

        AddCanvasElement(element, new Point(left, top));
        element.Focus();
    }

    private void CancelDraftPlacement()
    {
        if (_draftShell is not null)
        {
            DraftOverlayCanvas.Children.Remove(_draftShell);
        }

        DraftOverlayCanvas.Visibility = Visibility.Collapsed;
        _draftElement = null;
        _draftShell = null;
    }

    private void DetachDraftElement()
    {
        if (_draftElement is null)
        {
            return;
        }

        switch (VisualTreeHelper.GetParent(_draftElement))
        {
            case Panel panel:
                panel.Children.Remove(_draftElement);
                break;
            case Decorator decorator:
                decorator.Child = null;
                break;
            case ContentControl contentControl:
                contentControl.Content = null;
                break;
        }
    }
    private void ApplyImportedElementLayout(FrameworkElement element, FnbElementSnapshot snapshot)
    {
        AddCanvasElement(element, new Point(snapshot.Left, snapshot.Top));
        Panel.SetZIndex(element, snapshot.ZIndex);

        if (Math.Abs(snapshot.Rotation) > 0.01)
        {
            element.RenderTransformOrigin = new Point(0.5, 0.5);
            element.RenderTransform = new RotateTransform(snapshot.Rotation);
        }
    }

    private void ImportRichTextElement(FnbElementSnapshot snapshot)
    {
        var editor = new RichTextBox
        {
            Width = snapshot.Width > 0 ? snapshot.Width : 360,
            Height = snapshot.Height > 0 ? snapshot.Height : 180,
            Background = new SolidColorBrush(Color.FromArgb(236, 255, 255, 255)),
            BorderBrush = new SolidColorBrush(Color.FromRgb(144, 165, 188)),
            BorderThickness = new Thickness(1.2),
            Padding = new Thickness(10),
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            FontFamily = new FontFamily("Segoe UI"),
            FontSize = 18,
            AcceptsTab = true,
            IsDocumentEnabled = true
        };

        if (!string.IsNullOrWhiteSpace(snapshot.RichTextXaml))
        {
            try
            {
                editor.Document = (FlowDocument)XamlReader.Parse(snapshot.RichTextXaml);
            }
            catch
            {
                editor.Document.Blocks.Clear();
                editor.Document.Blocks.Add(new Paragraph(new Run(snapshot.Text ?? string.Empty)));
            }
        }

        ApplyImportedElementLayout(editor, snapshot);
    }

    private void ImportTextBoxElement(FnbElementSnapshot snapshot)
    {
        var textBox = new TextBox
        {
            Width = snapshot.Width > 0 ? snapshot.Width : 220,
            Height = snapshot.Height > 0 ? snapshot.Height : 180,
            Background = new SolidColorBrush(Color.FromRgb(254, 249, 181)),
            BorderBrush = new SolidColorBrush(Color.FromRgb(233, 220, 117)),
            BorderThickness = new Thickness(1),
            FontSize = 16,
            FontFamily = new FontFamily("Segoe UI"),
            TextWrapping = TextWrapping.Wrap,
            AcceptsReturn = true,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Padding = new Thickness(10),
            Text = snapshot.Text ?? string.Empty
        };

        ApplyImportedElementLayout(textBox, snapshot);
    }

    private void ImportImageElement(FnbElementSnapshot snapshot)
    {
        if (string.IsNullOrWhiteSpace(snapshot.ImagePngBase64))
        {
            return;
        }

        try
        {
            var imageBytes = Convert.FromBase64String(snapshot.ImagePngBase64);
            using var stream = new MemoryStream(imageBytes);

            var bitmap = new BitmapImage();
            bitmap.BeginInit();
            bitmap.CacheOption = BitmapCacheOption.OnLoad;
            bitmap.StreamSource = stream;
            bitmap.EndInit();
            bitmap.Freeze();

            var image = new Image
            {
                Source = bitmap,
                Width = snapshot.Width > 12 ? snapshot.Width - 12 : Math.Min(420, bitmap.PixelWidth),
                Height = snapshot.Height > 12 ? snapshot.Height - 12 : Math.Min(280, bitmap.PixelHeight),
                Stretch = Stretch.Uniform
            };

            var frame = new Border
            {
                BorderBrush = new SolidColorBrush(Color.FromRgb(72, 94, 118)),
                BorderThickness = new Thickness(1),
                Background = Brushes.White,
                Child = image,
                Padding = new Thickness(6),
                Tag = "image"
            };

            if (snapshot.Width > 0)
            {
                frame.Width = snapshot.Width;
            }

            if (snapshot.Height > 0)
            {
                frame.Height = snapshot.Height;
            }

            AttachImageRotation(frame);
            ApplyImportedElementLayout(frame, snapshot);
        }
        catch
        {
            // Ignore a broken embedded image so the rest of the note still restores.
        }
    }

    private void AttachImageRotation(Border frame)
    {
        frame.MouseWheel -= ImageFrame_MouseWheelRotate;
        frame.MouseWheel += ImageFrame_MouseWheelRotate;
    }

    private static void ImageFrame_MouseWheelRotate(object sender, MouseWheelEventArgs e)
    {
        if ((Keyboard.Modifiers & ModifierKeys.Control) == 0 || sender is not Border frame)
        {
            return;
        }

        var rotate = frame.RenderTransform as RotateTransform ?? new RotateTransform();
        frame.RenderTransformOrigin = new Point(0.5, 0.5);
        rotate.Angle += e.Delta > 0 ? 5 : -5;
        frame.RenderTransform = rotate;
        e.Handled = true;
    }

    private void InkSurface_StrokeCollected(object sender, InkCanvasStrokeCollectedEventArgs e)
    {
        var strokeId = Guid.NewGuid();
        e.Stroke.AddPropertyData(StrokeIdPropertyKey, strokeId.ToString("N"));

        if (AutoShapeEnabled && _currentTool is InkTool.Pen or InkTool.Highlighter)
        {
            if (_shapeService.TryConvertToShape(e.Stroke, out var normalizedStroke) && normalizedStroke is not null)
            {
                normalizedStroke.AddPropertyData(StrokeIdPropertyKey, strokeId.ToString("N"));
                InkSurface.Strokes.Remove(e.Stroke);
                InkSurface.Strokes.Add(normalizedStroke);
            }
        }

        StrokeCreated?.Invoke(this, new StrokeTimestampEventArgs(strokeId));
    }

    private void InkSurface_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (_currentTool is not (InkTool.Lasso or InkTool.Pan))
        {
            return;
        }

        var point = e.GetPosition(InkSurface);
        var hit = InkSurface.Strokes.FirstOrDefault(stroke => stroke.HitTest(point, 8));
        if (hit is null || !TryGetStrokeId(hit, out var strokeId))
        {
            return;
        }

        StrokeTapped?.Invoke(this, strokeId);
    }

    private void InkSurface_SelectionChanged(object sender, EventArgs e)
    {
        SelectionChangedByUser?.Invoke(this, EventArgs.Empty);
    }

    private void UpdateDrawingAttributes()
    {
        var attrs = InkSurface.DefaultDrawingAttributes.Clone();
        if (_currentTool == InkTool.Highlighter)
        {
            attrs.Color = _highlighterColor;
            attrs.IsHighlighter = true;
            attrs.Width = _highlighterThickness;
            attrs.Height = _highlighterThickness;
        }
        else
        {
            attrs.Color = _penColor;
            attrs.IsHighlighter = false;
            attrs.Width = _penThickness;
            attrs.Height = _penThickness;
        }

        attrs.IgnorePressure = false;
        attrs.FitToCurve = true;
        InkSurface.DefaultDrawingAttributes = attrs;
    }
}


