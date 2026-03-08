using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using FastNote.Controls;
using FastNote.Models;
using FastNote.Services;
using Microsoft.Win32;

namespace FastNote;

public partial class MainWindow : Window
{
    private readonly ObservableCollection<Divider> _dividers = [];
    private readonly Dictionary<Guid, NotePageControl> _pageViews = [];
    private readonly AudioSyncService _audioSyncService = new();
    private readonly List<ICloudSyncProvider> _cloudSyncProviders;

    private NoteDocument? _currentNote;
    private NotePageControl? _currentPage;
    private TimeSpan _audioDuration = TimeSpan.Zero;
    private bool _uiInitialized;
    private double _zoom = 1.0;
    private bool _isSidebarCollapsed;
    private bool _isWelcomeCollapsed;
    private const double MinZoom = 0.4;
    private const double MaxZoom = 3.0;
    private const double ZoomStep = 0.1;

    public MainWindow()
    {
        InitializeComponent();

        _cloudSyncProviders =
        [
            new LocalSnapshotSyncProvider(Path.Combine(AppContext.BaseDirectory, "snapshots")),
            new StubCloudSyncProvider("OneDrive"),
            new StubCloudSyncProvider("Google Drive"),
            new StubCloudSyncProvider("Dropbox"),
            new StubCloudSyncProvider("WebDAV")
        ];

        WireAudioEvents();
        SeedNotebook();
        RefreshNotebookTree();

        _uiInitialized = true;
        ApplySidebarState();
        ApplyWelcomeState();
        SetZoom(1.0);
        UpdateToolbarSummaries();
        StatusTextBlock.Text = "Ready: pen mode";
    }

    protected override void OnClosed(EventArgs e)
    {
        base.OnClosed(e);
        _audioSyncService.Dispose();
    }


    private void ToggleSidebarButton_Click(object sender, RoutedEventArgs e)
    {
        _isSidebarCollapsed = !_isSidebarCollapsed;
        ApplySidebarState();
    }


    private void CollapsedNotesButton_Click(object sender, RoutedEventArgs e)
    {
        _isSidebarCollapsed = false;
        ApplySidebarState();
        if (SidebarTabControl is not null)
        {
            SidebarTabControl.SelectedItem = NotesTabItem;
        }
    }

    private void CollapsedResultsButton_Click(object sender, RoutedEventArgs e)
    {
        _isSidebarCollapsed = false;
        ApplySidebarState();
        if (SidebarTabControl is not null)
        {
            SidebarTabControl.SelectedItem = ResultsTabItem;
        }
    }
    private void ToggleWelcomeButton_Click(object sender, RoutedEventArgs e)
    {
        _isWelcomeCollapsed = !_isWelcomeCollapsed;
        ApplyWelcomeState();
    }

    private void ApplySidebarState()
    {
        if (SidebarColumn is null || SidebarSplitterColumn is null || SidebarContentBorder is null || SidebarGridSplitter is null || CollapsedSidebarRail is null)
        {
            return;
        }

        SidebarColumn.Width = _isSidebarCollapsed ? new GridLength(84) : new GridLength(320);
        SidebarSplitterColumn.Width = _isSidebarCollapsed ? new GridLength(0) : new GridLength(5);
        SidebarContentBorder.Visibility = _isSidebarCollapsed ? Visibility.Collapsed : Visibility.Visible;
        CollapsedSidebarRail.Visibility = _isSidebarCollapsed ? Visibility.Visible : Visibility.Collapsed;
        SidebarGridSplitter.Visibility = _isSidebarCollapsed ? Visibility.Collapsed : Visibility.Visible;

        if (SidebarSubtitleTextBlock is not null)
        {
            SidebarSubtitleTextBlock.Visibility = _isSidebarCollapsed ? Visibility.Collapsed : Visibility.Visible;
        }

        if (ToggleSidebarButton is not null)
        {
            ToggleSidebarButton.Tag = _isSidebarCollapsed ? "" : "";
            ToggleSidebarButton.Content = _isSidebarCollapsed ? "展" : "收";
            ToggleSidebarButton.Width = _isSidebarCollapsed ? 44 : 52;
        }
    }

    private void ApplyWelcomeState()
    {
        if (WelcomeContentPanel is null)
        {
            return;
        }

        WelcomeContentPanel.Visibility = _isWelcomeCollapsed ? Visibility.Collapsed : Visibility.Visible;

        if (ToggleWelcomeButton is not null)
        {
            ToggleWelcomeButton.Tag = _isWelcomeCollapsed ? "" : "";
            ToggleWelcomeButton.Content = _isWelcomeCollapsed ? "展" : "收";
            ToggleWelcomeButton.Width = 52;
        }
    }
    private void SeedNotebook()
    {
        var divider = new Divider { Name = "Default Divider" };
        var subject = new Subject { Name = "General" };
        var note = new NoteDocument { Title = "Welcome Note" };
        note.Pages.Add(new NotePageModel { Template = PaperTemplate.Grid });
        subject.Notes.Add(note);
        divider.Subjects.Add(subject);
        _dividers.Add(divider);

        LoadNote(note);
    }

    private void RefreshNotebookTree(object? preferredSelection = null)
    {
        var selectedTag = preferredSelection;
        if (selectedTag is null && NotebookTreeView.SelectedItem is TreeViewItem currentNode)
        {
            selectedTag = currentNode.Tag;
        }

        if (selectedTag is null)
        {
            selectedTag = _currentNote;
        }

        NotebookTreeView.Items.Clear();

        foreach (var divider in _dividers)
        {
            var dividerNode = new TreeViewItem { Header = divider.Name, Tag = divider };
            foreach (var subject in divider.Subjects)
            {
                var subjectNode = new TreeViewItem { Header = subject.Name, Tag = subject };
                foreach (var note in subject.Notes)
                {
                    subjectNode.Items.Add(new TreeViewItem { Header = note.Title, Tag = note });
                }

                subjectNode.IsExpanded = true;
                dividerNode.Items.Add(subjectNode);
            }

            dividerNode.IsExpanded = true;
            NotebookTreeView.Items.Add(dividerNode);
        }

        if (selectedTag is not null)
        {
            SelectTreeItemByTag(selectedTag);
        }

        UpdateWorkspaceSummary();
        UpdateToolbarSummaries();
        UpdateSelectionHint();
    }

    private void LoadNote(NoteDocument note)
    {
        if (_currentNote is not null)
        {
            CaptureNoteState(_currentNote);
        }

        _currentNote = note;
        _pageViews.Clear();
        PagesHost.Children.Clear();

        foreach (var page in note.Pages)
        {
            AddPageView(page, scrollIntoView: false);
        }

        _currentPage = _pageViews.Values.FirstOrDefault();
        UpdateCurrentNoteHeader(note);
        StatusTextBlock.Text = $"Loaded note: {note.Title}";

        if (!string.IsNullOrWhiteSpace(note.AudioFilePath) && File.Exists(note.AudioFilePath))
        {
            _audioSyncService.LoadAudio(note.AudioFilePath);
            AudioStatusTextBlock.Text = "Audio: loaded";
        }
        else
        {
            AudioStatusTextBlock.Text = "Audio: idle";
            PositionTextBlock.Text = "00:00 / 00:00";
        }

        UpdateWorkspaceSummary();
        UpdateToolbarSummaries();
        UpdateSelectionHint(note);
    }

    private void AddPageView(NotePageModel page, bool scrollIntoView)
    {
        var pageControl = new NotePageControl();
        pageControl.BindModel(page);
        pageControl.SetTool(GetActiveTool());
        pageControl.SetPenThickness(ThicknessSlider.Value);
        pageControl.SetHighlighterThickness(Math.Max(8, ThicknessSlider.Value * 3));
        pageControl.SetPenColor(GetSelectedColor());
        pageControl.SetHighlighterColor(GetSelectedColor());

        if (!string.IsNullOrWhiteSpace(page.LinkedPdfPath))
        {
            var preview = PdfImportService.CreatePagePreview(page.LinkedPdfPath, page.LinkedPdfPageIndex ?? 0);
            pageControl.SetPdfContext(page.LinkedPdfPath, page.LinkedPdfPageIndex ?? 0, preview);
        }

        ApplyPageState(page, pageControl);

        pageControl.StrokeCreated += PageControl_StrokeCreated;
        pageControl.StrokeTapped += PageControl_StrokeTapped;
        pageControl.SelectionChangedByUser += (_, _) => _currentPage = pageControl;
        pageControl.PreviewMouseDown += (_, _) => _currentPage = pageControl;

        _pageViews[page.Id] = pageControl;
        PagesHost.Children.Add(pageControl);

        if (scrollIntoView)
        {
            pageControl.BringIntoView();
        }

        UpdateWorkspaceSummary();
        UpdateToolbarSummaries();
    }

    private void WireAudioEvents()
    {
        _audioSyncService.PositionUpdated += (_, pos) =>
        {
            PositionTextBlock.Text = $"{Format(pos)} / {Format(_audioDuration)}";
            UpdateToolbarSummaries();
        };

        _audioSyncService.DurationChanged += (_, duration) =>
        {
            _audioDuration = duration;
            PositionTextBlock.Text = $"{Format(TimeSpan.Zero)} / {Format(_audioDuration)}";
            UpdateToolbarSummaries();
        };

        _audioSyncService.RecordingStateChanged += (_, recording) =>
        {
            AudioStatusTextBlock.Text = recording ? "Audio: recording" : "Audio: recorded";
            UpdateToolbarSummaries();
        };

        _audioSyncService.PlaybackStateChanged += (_, playing) =>
        {
            AudioStatusTextBlock.Text = playing ? "Audio: playing" : "Audio: paused";
            UpdateToolbarSummaries();
        };
    }

    private static string Format(TimeSpan time) => $"{(int)time.TotalMinutes:00}:{time.Seconds:00}";

    private InkTool GetActiveTool()
    {
        if (HighlighterToggle?.IsChecked == true)
        {
            return InkTool.Highlighter;
        }

        if (StrokeEraserToggle?.IsChecked == true)
        {
            return InkTool.StrokeEraser;
        }

        if (PixelEraserToggle?.IsChecked == true)
        {
            return InkTool.PixelEraser;
        }

        if (LassoToggle?.IsChecked == true)
        {
            return InkTool.Lasso;
        }

        if (PanToggle?.IsChecked == true)
        {
            return InkTool.Pan;
        }

        return InkTool.Pen;
    }

    private Color GetSelectedColor()
    {
        if (ColorComboBox.SelectedItem is not ComboBoxItem item || item.Tag is not string hex)
        {
            return Colors.Black;
        }

        return (Color)ColorConverter.ConvertFromString(hex);
    }

    private void SetToolForAllPages(InkTool tool)
    {
        foreach (var page in _pageViews.Values)
        {
            page.SetTool(tool);
        }

        if (StatusTextBlock is not null)
        {
            StatusTextBlock.Text = $"Tool: {tool}";
        }

        UpdateWorkspaceSummary();
        UpdateToolbarSummaries();
    }


    private void ToolbarGroup_Expanded(object sender, RoutedEventArgs e)
    {
        if (sender is not Expander expanded)
        {
            return;
        }

        foreach (var group in new[] { WritingToolsExpander, ContentToolsExpander, SelectionToolsExpander, AudioToolsExpander, ViewToolsExpander })
        {
            if (group is null || ReferenceEquals(group, expanded))
            {
                continue;
            }

            group.IsExpanded = false;
        }
    }

    private void UpdateToolbarSummaries()
    {
        var toolLabel = GetActiveTool() switch
        {
            InkTool.Pen => "钢笔",
            InkTool.Highlighter => "荧光",
            InkTool.StrokeEraser => "整擦",
            InkTool.PixelEraser => "像擦",
            InkTool.Lasso => "套索",
            InkTool.Pan => "平移",
            _ => "钢笔"
        };

        var colorLabel = (ColorComboBox?.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "黑色";
        var templateLabel = (TemplateComboBox?.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "网格";
        var thickness = ThicknessSlider?.Value ?? 2.2;
        var pages = _currentNote?.Pages.Count ?? 0;
        var audioState = _audioSyncService.IsRecording ? "录音中" : _audioSyncService.IsPlaying ? "播放中" : "空闲";
        var speedLabel = (SpeedComboBox?.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "1.0x";
        var zoomText = $"{_zoom * 100:0}%";

        if (WritingToolsSummaryTextBlock is not null)
        {
            WritingToolsSummaryTextBlock.Text = $"{toolLabel} · {colorLabel} · {thickness:0.#}px";
        }

        if (ContentToolsSummaryTextBlock is not null)
        {
            ContentToolsSummaryTextBlock.Text = $"{pages} 页 · {templateLabel}";
        }

        if (SelectionToolsSummaryTextBlock is not null)
        {
            SelectionToolsSummaryTextBlock.Text = GetActiveTool() == InkTool.Lasso ? "套索已启用" : "等待选择";
        }

        if (AudioToolsSummaryTextBlock is not null)
        {
            AudioToolsSummaryTextBlock.Text = $"{audioState} · {speedLabel}";
        }

        if (ViewToolsSummaryTextBlock is not null)
        {
            ViewToolsSummaryTextBlock.Text = $"{zoomText} · {(pages > 0 ? pages + " 页" : "自由缩放")}";
        }
    }
    private void ToolToggle_Checked(object sender, RoutedEventArgs e)
    {
        if (!_uiInitialized)
        {
            return;
        }

        if (sender is not ToggleButton source)
        {
            return;
        }

        foreach (var toggle in new ToggleButton?[] { PenToggle, HighlighterToggle, StrokeEraserToggle, PixelEraserToggle, LassoToggle, PanToggle })
        {
            if (toggle is null)
            {
                continue;
            }

            if (!ReferenceEquals(toggle, source))
            {
                toggle.IsChecked = false;
            }
        }

        SetToolForAllPages(GetActiveTool());
    }

    private void ColorComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_uiInitialized)
        {
            return;
        }

        var color = GetSelectedColor();
        foreach (var page in _pageViews.Values)
        {
            page.SetPenColor(color);
            page.SetHighlighterColor(color);
        }

        UpdateWorkspaceSummary();
        UpdateToolbarSummaries();
    }

    private void ThicknessSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (!_uiInitialized)
        {
            return;
        }

        foreach (var page in _pageViews.Values)
        {
            page.SetPenThickness(ThicknessSlider.Value);
            page.SetHighlighterThickness(Math.Max(8, ThicknessSlider.Value * 3));
        }

        UpdateWorkspaceSummary();
        UpdateToolbarSummaries();
    }

    private void TemplateComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_uiInitialized)
        {
            return;
        }

        if (_currentPage is null || TemplateComboBox.SelectedItem is not ComboBoxItem selected || selected.Tag is not string value)
        {
            return;
        }

        if (!Enum.TryParse<PaperTemplate>(value, true, out var template))
        {
            return;
        }

        _currentPage.ApplyPaperTemplate(template);
        StatusTextBlock.Text = $"Template: {template}";
    }

    private void AddPageButton_Click(object sender, RoutedEventArgs e)
    {
        if (_currentNote is null)
        {
            return;
        }

        var template = TemplateComboBox.SelectedItem is ComboBoxItem selected && selected.Tag is string value && Enum.TryParse<PaperTemplate>(value, true, out var parsed)
            ? parsed
            : PaperTemplate.Grid;

        var model = new NotePageModel { Template = template };
        _currentNote.Pages.Add(model);
        AddPageView(model, scrollIntoView: true);
        _currentPage = _pageViews[model.Id];
        _currentNote.LastUpdated = DateTimeOffset.Now;
        StatusTextBlock.Text = "Added new page";
    }

    private void AddNoteButton_Click(object sender, RoutedEventArgs e)
    {
        var subject = ResolveActiveSubject();
        var defaultTitle = $"新笔记 {DateTime.Now:MM-dd HH:mm}";
        var titleInput = PromptForText("新增笔记", defaultTitle);
        var title = string.IsNullOrWhiteSpace(titleInput) ? defaultTitle : titleInput.Trim();
        var uniqueTitle = BuildUniqueNoteTitle(subject, title);

        var note = new NoteDocument { Title = uniqueTitle };
        note.Pages.Add(new NotePageModel { Template = PaperTemplate.Grid });

        subject.Notes.Add(note);
        RefreshNotebookTree();
        LoadNote(note);
        StatusTextBlock.Text = $"Created note: {uniqueTitle}";
    }

    private void ImportFnbButton_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Filter = "FastNote File|*.fnb",
            Multiselect = false,
            Title = "Import .fnb note"
        };

        if (dialog.ShowDialog(this) != true)
        {
            return;
        }

        var snapshot = NoteFileService.Load(dialog.FileName);
        var subject = ResolveActiveSubject();
        var fallbackTitle = Path.GetFileNameWithoutExtension(dialog.FileName);
        var title = BuildUniqueNoteTitle(subject, string.IsNullOrWhiteSpace(snapshot.Title) ? fallbackTitle : snapshot.Title);
        var note = BuildNoteFromSnapshot(snapshot, title);

        subject.Notes.Add(note);
        RefreshNotebookTree();
        LoadNote(note);
        RestoreSnapshotToLoadedNote(snapshot, note);
        StatusTextBlock.Text = $"Imported .fnb: {Path.GetFileName(dialog.FileName)}";
    }

    private void SaveFnbButton_Click(object sender, RoutedEventArgs e)
    {
        if (_currentNote is null)
        {
            return;
        }

        var dialog = new SaveFileDialog
        {
            Filter = "FastNote File|*.fnb",
            DefaultExt = ".fnb",
            AddExtension = true,
            FileName = SanitizeFileName(_currentNote.Title) + ".fnb"
        };

        if (dialog.ShowDialog(this) != true)
        {
            return;
        }

        var snapshot = BuildFnbSnapshot(_currentNote);
        NoteFileService.Save(dialog.FileName, snapshot);
        StatusTextBlock.Text = $"Saved .fnb: {Path.GetFileName(dialog.FileName)}";
    }

    private void ExportPdfButton_Click(object sender, RoutedEventArgs e)
    {
        if (_currentNote is null)
        {
            return;
        }

        var dialog = new SaveFileDialog
        {
            Filter = "PDF File|*.pdf",
            DefaultExt = ".pdf",
            AddExtension = true,
            FileName = SanitizeFileName(_currentNote.Title) + ".pdf"
        };

        if (dialog.ShowDialog(this) != true)
        {
            return;
        }

        var visuals = _currentNote.Pages
            .Select(model => _pageViews.TryGetValue(model.Id, out var page) ? page : null)
            .Where(page => page is not null)
            .Cast<FrameworkElement>()
            .ToList();

        if (visuals.Count == 0)
        {
            StatusTextBlock.Text = "No page to export";
            return;
        }

        PdfExportService.ExportPagesToPdf(dialog.FileName, visuals);
        StatusTextBlock.Text = $"Exported PDF: {Path.GetFileName(dialog.FileName)}";
    }

    private void AddTextButton_Click(object sender, RoutedEventArgs e)
    {
        _currentPage?.AddTextBox();
        StatusTextBlock.Text = "Inserted rich text box";
    }

    private void AddStickyButton_Click(object sender, RoutedEventArgs e)
    {
        _currentPage?.AddStickyNote();
        StatusTextBlock.Text = "Inserted sticky note";
    }

    private void InsertImageButton_Click(object sender, RoutedEventArgs e)
    {
        if (_currentPage is null)
        {
            return;
        }

        var dialog = new OpenFileDialog
        {
            Filter = "Image files|*.png;*.jpg;*.jpeg;*.bmp;*.webp",
            Multiselect = false
        };

        if (dialog.ShowDialog(this) != true)
        {
            return;
        }

        _currentPage.AddImage(dialog.FileName);
        StatusTextBlock.Text = $"Image inserted: {Path.GetFileName(dialog.FileName)}";
    }

    private void InsertWebClipButton_Click(object sender, RoutedEventArgs e)
    {
        if (_currentPage is null)
        {
            return;
        }

        var imageDialog = new OpenFileDialog
        {
            Filter = "Image files|*.png;*.jpg;*.jpeg;*.bmp;*.webp",
            Multiselect = false,
            Title = "Select web clip screenshot"
        };

        if (imageDialog.ShowDialog(this) != true)
        {
            return;
        }

        var url = PromptForText("Web Clip Source URL", "https://");
        if (string.IsNullOrWhiteSpace(url))
        {
            url = "https://";
        }

        _currentPage.AddWebClip(imageDialog.FileName, url);
        StatusTextBlock.Text = "Web clip inserted with source metadata";
    }

    private void ImportPdfButton_Click(object sender, RoutedEventArgs e)
    {
        if (_currentNote is null)
        {
            return;
        }

        var dialog = new OpenFileDialog
        {
            Filter = "PDF files|*.pdf",
            Multiselect = false
        };

        if (dialog.ShowDialog(this) != true)
        {
            return;
        }

        var mode = PromptPdfImportMode();
        if (mode == PdfImportMode.Cancel)
        {
            return;
        }

        var linkedPages = PdfImportService.ImportAsLinkedPages(dialog.FileName);
        if (mode == PdfImportMode.AsPages)
        {
            foreach (var page in linkedPages)
            {
                _currentNote.Pages.Add(page);
                AddPageView(page, scrollIntoView: false);
            }

            _currentNote.LastUpdated = DateTimeOffset.Now;
            StatusTextBlock.Text = $"PDF imported to current note: {linkedPages.Count} pages";
            return;
        }

        var subject = ResolveActiveSubject();
        var title = BuildUniqueNoteTitle(subject, Path.GetFileNameWithoutExtension(dialog.FileName));
        var newNote = new NoteDocument { Title = title };
        foreach (var page in linkedPages)
        {
            newNote.Pages.Add(page);
        }

        subject.Notes.Add(newNote);
        RefreshNotebookTree();
        LoadNote(newNote);
        StatusTextBlock.Text = $"PDF imported as new note: {title} ({linkedPages.Count} pages)";
    }

    private void InsertBlankAfterPdfButton_Click(object sender, RoutedEventArgs e)
    {
        if (_currentNote is null || _currentPage?.Model is null)
        {
            return;
        }

        var currentModel = _currentPage.Model;
        var index = _currentNote.Pages.IndexOf(currentModel);
        if (index < 0)
        {
            return;
        }

        var page = new NotePageModel { Template = PaperTemplate.Grid };
        _currentNote.Pages.Insert(index + 1, page);

        ReloadCurrentNoteKeepingSelection(page.Id);
        StatusTextBlock.Text = "Inserted blank note page after current page";
    }

    private void RecolorSelectionButton_Click(object sender, RoutedEventArgs e)
    {
        _currentPage?.ChangeSelectionColor(GetSelectedColor());
        StatusTextBlock.Text = "Selection recolored";
    }

    private void ConvertSelectionButton_Click(object sender, RoutedEventArgs e)
    {
        if (_currentPage is null)
        {
            return;
        }

        var ok = _currentPage.ConvertSelectionToText();
        StatusTextBlock.Text = ok
            ? "Selection converted to editable text placeholder"
            : "No selection to convert";
    }

    private void BringFrontButton_Click(object sender, RoutedEventArgs e)
    {
        _currentPage?.BringSelectionToFront();
        StatusTextBlock.Text = "Selection moved to front layer";
    }

    private void SendBackButton_Click(object sender, RoutedEventArgs e)
    {
        _currentPage?.SendSelectionToBack();
        StatusTextBlock.Text = "Selection moved to back layer";
    }

    private void RecordToggle_Checked(object sender, RoutedEventArgs e)
    {
        if (_currentNote is null)
        {
            RecordToggle.IsChecked = false;
            return;
        }

        var audioFolder = Path.Combine(AppContext.BaseDirectory, "audio");
        _audioSyncService.StartRecording(audioFolder, _currentNote.Id.ToString("N"));
        StatusTextBlock.Text = "Recording started";
    }

    private void RecordToggle_Unchecked(object sender, RoutedEventArgs e)
    {
        if (!_audioSyncService.IsRecording)
        {
            return;
        }

        var filePath = _audioSyncService.StopRecording();
        if (_currentNote is not null && !string.IsNullOrWhiteSpace(filePath))
        {
            _currentNote.AudioFilePath = filePath;
            _currentNote.LastUpdated = DateTimeOffset.Now;
            SyncCurrentNote();
        }

        StatusTextBlock.Text = "Recording stopped";
    }

    private void PlayToggle_Checked(object sender, RoutedEventArgs e)
    {
        if (_currentNote is null || string.IsNullOrWhiteSpace(_currentNote.AudioFilePath) || !File.Exists(_currentNote.AudioFilePath))
        {
            PlayToggle.IsChecked = false;
            StatusTextBlock.Text = "No audio to play";
            return;
        }

        _audioSyncService.LoadAudio(_currentNote.AudioFilePath);
        _audioSyncService.Play();
        StatusTextBlock.Text = "Playback started";
    }

    private void PlayToggle_Unchecked(object sender, RoutedEventArgs e)
    {
        if (!_audioSyncService.IsPlaying)
        {
            return;
        }

        _audioSyncService.Pause();
        StatusTextBlock.Text = "Playback paused";
    }

    private void BackAudioButton_Click(object sender, RoutedEventArgs e)
    {
        _audioSyncService.Skip(TimeSpan.FromSeconds(-10));
    }

    private void ForwardAudioButton_Click(object sender, RoutedEventArgs e)
    {
        _audioSyncService.Skip(TimeSpan.FromSeconds(10));
    }

    private void SpeedComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_uiInitialized)
        {
            return;
        }

        if (SpeedComboBox.SelectedItem is not ComboBoxItem selected || selected.Tag is not string value)
        {
            return;
        }

        if (double.TryParse(value, out var speed))
        {
            _audioSyncService.SpeedRatio = speed;
            StatusTextBlock.Text = $"Playback speed: {speed:0.0}x";
        }

        UpdateWorkspaceSummary();
        UpdateToolbarSummaries();
    }

    private void ZoomOutButton_Click(object sender, RoutedEventArgs e)
    {
        SetZoom(_zoom - ZoomStep);
    }

    private void ZoomInButton_Click(object sender, RoutedEventArgs e)
    {
        SetZoom(_zoom + ZoomStep);
    }

    private void ZoomResetButton_Click(object sender, RoutedEventArgs e)
    {
        SetZoom(1.0);
    }

    private void FitWidthButton_Click(object sender, RoutedEventArgs e)
    {
        if (PagesHost.Children.Count == 0)
        {
            return;
        }

        if (PagesHost.Children[0] is not FrameworkElement firstPage)
        {
            return;
        }

        firstPage.UpdateLayout();
        var pageWidth = firstPage.ActualWidth;
        if (pageWidth <= 0)
        {
            return;
        }

        var viewportWidth = PageScrollViewer.ViewportWidth;
        if (viewportWidth <= 0)
        {
            PageScrollViewer.UpdateLayout();
            viewportWidth = PageScrollViewer.ViewportWidth;
        }

        if (viewportWidth <= 0)
        {
            return;
        }

        var target = (viewportWidth - 36) / pageWidth;
        SetZoom(target);
    }

    private void PageScrollViewer_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        if ((Keyboard.Modifiers & ModifierKeys.Control) == 0)
        {
            return;
        }

        SetZoom(e.Delta > 0 ? _zoom + ZoomStep : _zoom - ZoomStep);
        e.Handled = true;
    }

    private void SetZoom(double zoom)
    {
        _zoom = Math.Clamp(zoom, MinZoom, MaxZoom);

        if (PagesZoomTransform is not null)
        {
            PagesZoomTransform.ScaleX = _zoom;
            PagesZoomTransform.ScaleY = _zoom;
        }

        var text = $"{_zoom * 100:0}%";
        if (ZoomToolbarTextBlock is not null)
        {
            ZoomToolbarTextBlock.Text = text;
        }

        if (ZoomStatusTextBlock is not null)
        {
            ZoomStatusTextBlock.Text = $"Zoom: {text}";
        }

        if (HeaderZoomTextBlock is not null)
        {
            HeaderZoomTextBlock.Text = text;
        }

        UpdateWorkspaceSummary();
        UpdateToolbarSummaries();
    }

    private void PageControl_StrokeCreated(object? sender, StrokeTimestampEventArgs e)
    {
        if (_currentNote is null || !_audioSyncService.IsRecording)
        {
            return;
        }

        _currentNote.StrokeAudioMap[e.StrokeId] = _audioSyncService.CurrentRecordingElapsed;
        _currentNote.LastUpdated = DateTimeOffset.Now;
    }

    private void PageControl_StrokeTapped(object? sender, Guid strokeId)
    {
        if (_currentNote is null || !_currentNote.StrokeAudioMap.TryGetValue(strokeId, out var target))
        {
            return;
        }

        if (!string.IsNullOrWhiteSpace(_currentNote.AudioFilePath) && File.Exists(_currentNote.AudioFilePath))
        {
            _audioSyncService.LoadAudio(_currentNote.AudioFilePath);
            _audioSyncService.Seek(target);
            _audioSyncService.Play();
            PlayToggle.IsChecked = true;
            StatusTextBlock.Text = $"Audio synced to stroke: {Format(target)}";
        }

        UpdateWorkspaceSummary();
        UpdateToolbarSummaries();
    }

    private void NotebookTreeView_SelectedItemChanged(object sender, RoutedPropertyChangedEventArgs<object> e)
    {
        UpdateSelectionHint();

        if (NotebookTreeView.SelectedItem is not TreeViewItem treeNode || treeNode.Tag is not NoteDocument note)
        {
            return;
        }

        if (!ReferenceEquals(_currentNote, note))
        {
            LoadNote(note);
        }
    }

    private void SearchButton_Click(object sender, RoutedEventArgs e)
    {
        if (_currentNote is not null)
        {
            CaptureNoteState(_currentNote);
        }

        var keyword = SearchTextBox.Text;
        var notes = _dividers.SelectMany(d => d.Subjects).SelectMany(s => s.Notes).ToArray();

        var textResults = SearchService.SearchText(notes, ResolvePageText, keyword);
        var ocrResults = SearchService.SearchHandwritingOcrPlaceholder(keyword);
        var pdfResults = SearchService.SearchPdfTextPlaceholder(keyword);

        SearchResultsListBox.ItemsSource = textResults.Concat(ocrResults).Concat(pdfResults).ToList();
        StatusTextBlock.Text = "Search completed";
    }

    private void ClearSearchButton_Click(object sender, RoutedEventArgs e)
    {
        SearchTextBox.Clear();
        SearchResultsListBox.ItemsSource = null;
        StatusTextBlock.Text = "Search cleared";
    }

    private string ResolvePageText(Guid pageId)
    {
        if (_pageViews.TryGetValue(pageId, out var page))
        {
            return page.ExtractTypedText();
        }

        var model = _dividers.SelectMany(d => d.Subjects)
            .SelectMany(s => s.Notes)
            .SelectMany(n => n.Pages)
            .FirstOrDefault(p => p.Id == pageId);

        if (model is null || model.Elements.Count == 0)
        {
            return string.Empty;
        }

        return string.Join(Environment.NewLine, model.Elements
            .Select(element => element.Text)
            .Where(text => !string.IsNullOrWhiteSpace(text)));
    }

    private void SyncCurrentNote()
    {
        if (_currentNote is null)
        {
            return;
        }

        foreach (var provider in _cloudSyncProviders)
        {
            if (!provider.IsConfigured())
            {
                continue;
            }

            provider.Sync(_currentNote);
        }

        UpdateWorkspaceSummary();
        UpdateToolbarSummaries();
    }

    private void ReloadCurrentNoteKeepingSelection(Guid pageId)
    {
        if (_currentNote is null)
        {
            return;
        }

        LoadNote(_currentNote);
        if (!_pageViews.TryGetValue(pageId, out var page))
        {
            return;
        }

        _currentPage = page;
        page.BringIntoView();
    }

    private Subject ResolveActiveSubject()
    {
        if (NotebookTreeView.SelectedItem is TreeViewItem { Tag: Subject selectedSubject })
        {
            return selectedSubject;
        }

        if (NotebookTreeView.SelectedItem is TreeViewItem { Tag: NoteDocument note })
        {
            var subject = FindSubjectByNote(note);
            if (subject is not null)
            {
                return subject;
            }
        }

        var fallback = _dividers.SelectMany(d => d.Subjects).FirstOrDefault();
        if (fallback is not null)
        {
            return fallback;
        }

        var divider = _dividers.FirstOrDefault();
        if (divider is null)
        {
            divider = new Divider { Name = "Default Divider" };
            _dividers.Add(divider);
        }

        var subjectCreated = new Subject { Name = "General" };
        divider.Subjects.Add(subjectCreated);
        return subjectCreated;
    }

    private Subject? FindSubjectByNote(NoteDocument note)
    {
        foreach (var subject in _dividers.SelectMany(d => d.Subjects))
        {
            if (subject.Notes.Contains(note))
            {
                return subject;
            }
        }

        return null;
    }

    private static string BuildUniqueNoteTitle(Subject subject, string title)
    {
        var baseTitle = string.IsNullOrWhiteSpace(title) ? "Untitled" : title.Trim();
        var candidate = baseTitle;
        var index = 2;

        while (subject.Notes.Any(n => n.Title.Equals(candidate, StringComparison.OrdinalIgnoreCase)))
        {
            candidate = $"{baseTitle} ({index})";
            index++;
        }

        return candidate;
    }

    private void UpdateWorkspaceSummary()
    {
        var notesCount = _dividers.SelectMany(d => d.Subjects).Sum(subject => subject.Notes.Count);
        var pageCount = _dividers.SelectMany(d => d.Subjects).SelectMany(subject => subject.Notes).Sum(note => note.Pages.Count);
        WorkspaceSummaryTextBlock.Text = $"{notesCount} note{(notesCount == 1 ? string.Empty : "s")} · {pageCount} page{(pageCount == 1 ? string.Empty : "s")}";
    }

    private void UpdateCurrentNoteHeader(NoteDocument note)
    {
        var firstTemplate = note.Pages.FirstOrDefault()?.Template.ToString() ?? "Empty";
        CurrentNoteTitleTextBlock.Text = note.Title;
        CurrentNoteMetaTextBlock.Text = $"{note.Pages.Count} page{(note.Pages.Count == 1 ? string.Empty : "s")} · {firstTemplate} · Updated {note.LastUpdated:MM-dd HH:mm}";
    }

    private NoteDocument BuildNoteFromSnapshot(FnbNoteSnapshot snapshot, string title)
    {
        var note = new NoteDocument
        {
            Title = title,
            AudioFilePath = snapshot.AudioFilePath,
            LastUpdated = snapshot.SavedAt
        };

        foreach (var pair in snapshot.StrokeAudioMapSeconds)
        {
            if (Guid.TryParse(pair.Key, out var strokeId))
            {
                note.StrokeAudioMap[strokeId] = TimeSpan.FromSeconds(pair.Value);
            }
        }

        foreach (var pageSnapshot in snapshot.Pages)
        {
            var template = Enum.TryParse(pageSnapshot.Template, true, out PaperTemplate parsedTemplate)
                ? parsedTemplate
                : PaperTemplate.Grid;

            var pageModel = new NotePageModel
            {
                Template = template,
                LinkedPdfPath = pageSnapshot.LinkedPdfPath,
                LinkedPdfPageIndex = pageSnapshot.LinkedPdfPageIndex,
                InkData = string.IsNullOrWhiteSpace(pageSnapshot.InkIsfBase64)
                    ? []
                    : Convert.FromBase64String(pageSnapshot.InkIsfBase64),
                Elements = pageSnapshot.Elements.Select(CloneElementSnapshot).ToList()
            };

            note.Pages.Add(pageModel);
        }

        if (note.Pages.Count == 0)
        {
            note.Pages.Add(new NotePageModel { Template = PaperTemplate.Grid });
        }

        return note;
    }

    private void RestoreSnapshotToLoadedNote(FnbNoteSnapshot snapshot, NoteDocument note)
    {
        for (var i = 0; i < note.Pages.Count && i < snapshot.Pages.Count; i++)
        {
            var pageModel = note.Pages[i];
            var pageSnapshot = snapshot.Pages[i];
            pageModel.InkData = string.IsNullOrWhiteSpace(pageSnapshot.InkIsfBase64)
                ? []
                : Convert.FromBase64String(pageSnapshot.InkIsfBase64);
            pageModel.Elements = pageSnapshot.Elements.Select(CloneElementSnapshot).ToList();

            if (!_pageViews.TryGetValue(pageModel.Id, out var pageControl))
            {
                continue;
            }

            pageControl.ClearPageContent();
            pageControl.BindModel(pageModel);
            pageControl.SetTool(GetActiveTool());
            pageControl.SetPenThickness(ThicknessSlider.Value);
            pageControl.SetHighlighterThickness(Math.Max(8, ThicknessSlider.Value * 3));
            pageControl.SetPenColor(GetSelectedColor());
            pageControl.SetHighlighterColor(GetSelectedColor());

            if (!string.IsNullOrWhiteSpace(pageModel.LinkedPdfPath))
            {
                var preview = PdfImportService.CreatePagePreview(pageModel.LinkedPdfPath, pageModel.LinkedPdfPageIndex ?? 0);
                pageControl.SetPdfContext(pageModel.LinkedPdfPath, pageModel.LinkedPdfPageIndex ?? 0, preview);
            }

            ApplyPageState(pageModel, pageControl);
        }

        UpdateCurrentNoteHeader(note);
        UpdateWorkspaceSummary();
        UpdateToolbarSummaries();
    }

    private FnbNoteSnapshot BuildFnbSnapshot(NoteDocument note)
    {
        CaptureNoteState(note);

        var snapshot = new FnbNoteSnapshot
        {
            Title = note.Title,
            SavedAt = DateTimeOffset.Now,
            AudioFilePath = note.AudioFilePath
        };

        foreach (var pair in note.StrokeAudioMap)
        {
            snapshot.StrokeAudioMapSeconds[pair.Key.ToString("N")] = pair.Value.TotalSeconds;
        }

        foreach (var pageModel in note.Pages)
        {
            var pageSnapshot = new FnbPageSnapshot
            {
                Template = pageModel.Template.ToString(),
                LinkedPdfPath = pageModel.LinkedPdfPath,
                LinkedPdfPageIndex = pageModel.LinkedPdfPageIndex,
                InkIsfBase64 = pageModel.InkData.Length == 0 ? string.Empty : Convert.ToBase64String(pageModel.InkData),
                Elements = pageModel.Elements.Select(CloneElementSnapshot).ToList()
            };

            snapshot.Pages.Add(pageSnapshot);
        }

        return snapshot;
    }

    private static string SanitizeFileName(string name)
    {
        var invalid = Path.GetInvalidFileNameChars();
        var sanitized = new string(name.Select(c => invalid.Contains(c) ? '_' : c).ToArray());
        return string.IsNullOrWhiteSpace(sanitized) ? "note" : sanitized;
    }

    private PdfImportMode PromptPdfImportMode()
    {
        var result = MessageBox.Show(
            this,
            "选择导入方式:\n是(Yes): 作为新页面加入当前笔记\n否(No): 作为新建笔记加入\n取消: 放弃导入",
            "导入 PDF",
            MessageBoxButton.YesNoCancel,
            MessageBoxImage.Question);

        return result switch
        {
            MessageBoxResult.Yes => PdfImportMode.AsPages,
            MessageBoxResult.No => PdfImportMode.AsNewNote,
            _ => PdfImportMode.Cancel
        };
    }

    private static string PromptForText(string title, string defaultValue)
    {
        var dialog = new Window
        {
            Title = title,
            Width = 480,
            Height = 180,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            ResizeMode = ResizeMode.NoResize,
            WindowStyle = WindowStyle.ToolWindow,
            Background = Brushes.White
        };

        var panel = new DockPanel { Margin = new Thickness(16) };
        var textBox = new TextBox
        {
            Text = defaultValue,
            Height = 32,
            VerticalContentAlignment = VerticalAlignment.Center
        };
        DockPanel.SetDock(textBox, Dock.Top);

        var buttons = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(0, 12, 0, 0)
        };

        var okButton = new Button { Content = "OK", Width = 72, IsDefault = true };
        var cancelButton = new Button { Content = "Cancel", Width = 72, Margin = new Thickness(8, 0, 0, 0), IsCancel = true };

        okButton.Click += (_, _) => dialog.DialogResult = true;
        cancelButton.Click += (_, _) => dialog.DialogResult = false;

        buttons.Children.Add(okButton);
        buttons.Children.Add(cancelButton);

        panel.Children.Add(textBox);
        panel.Children.Add(buttons);

        dialog.Content = panel;

        var result = dialog.ShowDialog();
        return result == true ? textBox.Text : string.Empty;
    }


    private void AddDividerButton_Click(object sender, RoutedEventArgs e)
    {
        var name = PromptForText("新建分组", $"Divider {_dividers.Count + 1}");
        if (string.IsNullOrWhiteSpace(name))
        {
            return;
        }

        var divider = new Divider { Name = name.Trim() };
        divider.Subjects.Add(new Subject { Name = "General" });
        _dividers.Add(divider);
        RefreshNotebookTree(divider);
        StatusTextBlock.Text = $"Created divider: {divider.Name}";
    }

    private void AddSubjectButton_Click(object sender, RoutedEventArgs e)
    {
        var divider = ResolveActiveDivider();
        var name = PromptForText("新建主题", $"Subject {divider.Subjects.Count + 1}");
        if (string.IsNullOrWhiteSpace(name))
        {
            return;
        }

        var subject = new Subject { Name = name.Trim() };
        divider.Subjects.Add(subject);
        RefreshNotebookTree(subject);
        StatusTextBlock.Text = $"Created subject: {subject.Name}";
    }

    private void RenameNodeButton_Click(object sender, RoutedEventArgs e)
    {
        var selected = GetSelectedNodeTag();
        switch (selected)
        {
            case Divider divider:
            {
                var name = PromptForText("重命名分组", divider.Name);
                if (string.IsNullOrWhiteSpace(name)) return;
                divider.Name = name.Trim();
                RefreshNotebookTree(divider);
                StatusTextBlock.Text = $"Renamed divider: {divider.Name}";
                break;
            }
            case Subject subject:
            {
                var name = PromptForText("重命名主题", subject.Name);
                if (string.IsNullOrWhiteSpace(name)) return;
                subject.Name = name.Trim();
                RefreshNotebookTree(subject);
                StatusTextBlock.Text = $"Renamed subject: {subject.Name}";
                break;
            }
            case NoteDocument note:
            {
                var name = PromptForText("重命名笔记", note.Title);
                if (string.IsNullOrWhiteSpace(name)) return;
                note.Title = name.Trim();
                note.LastUpdated = DateTimeOffset.Now;
                RefreshNotebookTree(note);
                UpdateCurrentNoteHeader(note);
                StatusTextBlock.Text = $"Renamed note: {note.Title}";
                break;
            }
        }
    }

    private void DeleteNodeButton_Click(object sender, RoutedEventArgs e)
    {
        var selected = GetSelectedNodeTag();
        switch (selected)
        {
            case Divider divider:
            {
                _dividers.Remove(divider);
                EnsureWorkspaceHasContainer();
                HandleSelectionAfterDeletion();
                StatusTextBlock.Text = $"Deleted divider: {divider.Name}";
                break;
            }
            case Subject subject:
            {
                var parentDivider = FindDividerBySubject(subject);
                if (parentDivider is null) return;
                parentDivider.Subjects.Remove(subject);
                EnsureWorkspaceHasContainer();
                HandleSelectionAfterDeletion();
                StatusTextBlock.Text = $"Deleted subject: {subject.Name}";
                break;
            }
            case NoteDocument note:
            {
                var subject = FindSubjectByNote(note);
                if (subject is null) return;
                subject.Notes.Remove(note);
                if (ReferenceEquals(_currentNote, note))
                {
                    ClearCurrentNoteView();
                }
                HandleSelectionAfterDeletion();
                StatusTextBlock.Text = $"Deleted note: {note.Title}";
                break;
            }
        }
    }

    private void MoveUpButton_Click(object sender, RoutedEventArgs e)
    {
        MoveSelectedNode(-1);
    }

    private void MoveDownButton_Click(object sender, RoutedEventArgs e)
    {
        MoveSelectedNode(1);
    }

    private void MoveSelectedNode(int direction)
    {
        var selected = GetSelectedNodeTag();
        switch (selected)
        {
            case Divider divider:
            {
                MoveItem(_dividers, divider, direction);
                RefreshNotebookTree(divider);
                break;
            }
            case Subject subject:
            {
                var parentDivider = FindDividerBySubject(subject);
                if (parentDivider is null) return;
                MoveItem(parentDivider.Subjects, subject, direction);
                RefreshNotebookTree(subject);
                break;
            }
            case NoteDocument note:
            {
                var subject = FindSubjectByNote(note);
                if (subject is null) return;
                MoveItem(subject.Notes, note, direction);
                RefreshNotebookTree(note);
                break;
            }
        }
    }

    private void CaptureNoteState(NoteDocument note)
    {
        foreach (var pageModel in note.Pages)
        {
            if (_pageViews.TryGetValue(pageModel.Id, out var pageControl))
            {
                pageModel.InkData = pageControl.ExportInkData();
                pageModel.Elements = pageControl.ExportElements().Select(CloneElementSnapshot).ToList();
            }
        }
    }

    private void ApplyPageState(NotePageModel pageModel, NotePageControl pageControl)
    {
        if (pageModel.InkData.Length > 0)
        {
            pageControl.ImportInkData(pageModel.InkData);
        }

        if (pageModel.Elements.Count > 0)
        {
            pageControl.ImportElements(pageModel.Elements.Select(CloneElementSnapshot));
        }
    }

    private static FnbElementSnapshot CloneElementSnapshot(FnbElementSnapshot snapshot)
    {
        return new FnbElementSnapshot
        {
            Kind = snapshot.Kind,
            Left = snapshot.Left,
            Top = snapshot.Top,
            Width = snapshot.Width,
            Height = snapshot.Height,
            ZIndex = snapshot.ZIndex,
            Rotation = snapshot.Rotation,
            Text = snapshot.Text,
            RichTextXaml = snapshot.RichTextXaml,
            ImagePngBase64 = snapshot.ImagePngBase64
        };
    }

    private object? GetSelectedNodeTag()
    {
        return (NotebookTreeView.SelectedItem as TreeViewItem)?.Tag;
    }

    private void UpdateSelectionHint(object? selected = null)
    {
        if (SelectionHintTextBlock is null)
        {
            return;
        }

        var item = selected ?? GetSelectedNodeTag();
        SelectionHintTextBlock.Text = item switch
        {
            Divider divider => $"分组: {divider.Name} · {divider.Subjects.Count} 个主题",
            Subject subject => $"主题: {subject.Name} · {subject.Notes.Count} 篇笔记",
            NoteDocument note => $"笔记: {note.Title} · {note.Pages.Count} 页",
            _ => "选择一个分组、主题或笔记后可操作"
        };
    }

    private void SelectTreeItemByTag(object target)
    {
        foreach (var dividerNode in NotebookTreeView.Items.OfType<TreeViewItem>())
        {
            if (TrySelectTreeNode(dividerNode, target))
            {
                return;
            }
        }
    }

    private static bool TrySelectTreeNode(TreeViewItem node, object target)
    {
        if (ReferenceEquals(node.Tag, target))
        {
            node.IsSelected = true;
            node.BringIntoView();
            return true;
        }

        foreach (var child in node.Items.OfType<TreeViewItem>())
        {
            if (TrySelectTreeNode(child, target))
            {
                node.IsExpanded = true;
                return true;
            }
        }

        return false;
    }

    private Divider ResolveActiveDivider()
    {
        if (GetSelectedNodeTag() is Divider divider)
        {
            return divider;
        }

        if (GetSelectedNodeTag() is Subject subject)
        {
            return FindDividerBySubject(subject) ?? _dividers.First();
        }

        if (GetSelectedNodeTag() is NoteDocument note)
        {
            var owner = FindSubjectByNote(note);
            if (owner is not null)
            {
                return FindDividerBySubject(owner) ?? _dividers.First();
            }
        }

        EnsureWorkspaceHasContainer();
        return _dividers.First();
    }

    private Divider? FindDividerBySubject(Subject subject)
    {
        return _dividers.FirstOrDefault(divider => divider.Subjects.Contains(subject));
    }

    private void EnsureWorkspaceHasContainer()
    {
        if (_dividers.Count == 0)
        {
            var divider = new Divider { Name = "Default Divider" };
            divider.Subjects.Add(new Subject { Name = "General" });
            _dividers.Add(divider);
            return;
        }

        foreach (var divider in _dividers.Where(d => d.Subjects.Count == 0))
        {
            divider.Subjects.Add(new Subject { Name = "General" });
        }
    }

    private void HandleSelectionAfterDeletion()
    {
        var fallbackNote = _dividers.SelectMany(d => d.Subjects).SelectMany(s => s.Notes).FirstOrDefault();
        object? preferredSelection = fallbackNote;
        preferredSelection ??= _dividers.SelectMany(d => d.Subjects).FirstOrDefault();
        preferredSelection ??= _dividers.FirstOrDefault();

        RefreshNotebookTree(preferredSelection);
        if (fallbackNote is not null)
        {
            LoadNote(fallbackNote);
            return;
        }

        ClearCurrentNoteView();
    }

    private void ClearCurrentNoteView()
    {
        _currentNote = null;
        _currentPage = null;
        _pageViews.Clear();
        PagesHost.Children.Clear();
        CurrentNoteTitleTextBlock.Text = "No note selected";
        CurrentNoteMetaTextBlock.Text = "Create a note or select one from the sidebar";
        AudioStatusTextBlock.Text = "Audio: idle";
        PositionTextBlock.Text = "00:00 / 00:00";
        UpdateSelectionHint();
    }

    private static void MoveItem<T>(ObservableCollection<T> collection, T item, int direction)
    {
        var index = collection.IndexOf(item);
        if (index < 0)
        {
            return;
        }

        var targetIndex = Math.Clamp(index + direction, 0, collection.Count - 1);
        if (targetIndex == index)
        {
            return;
        }

        collection.Move(index, targetIndex);
    }
    private enum PdfImportMode
    {
        AsPages,
        AsNewNote,
        Cancel
    }
}



















