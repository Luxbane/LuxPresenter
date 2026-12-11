using System.Collections.ObjectModel;
using System.IO;
using System.Windows;
using System.Windows.Input;
using LuxPresenter.Models;
using LuxPresenter.Services;
using LuxPresenter.ViewModels;
using Microsoft.Win32;

namespace LuxPresenter.Views;

public partial class BackgroundOptionsWindow : Window
{
    // All supported media file extensions for backgrounds (Images and Motion Videos)
    private const string MediaFilter =
        "All Background Media (*.jpg;*.jpeg;*.png;*.bmp;*.gif;*.webp;*.mp4;*.avi;*.wmv;*.mov;*.mkv;*.m4v;*.flv;*.webm;*.ts)|" +
        "*.jpg;*.jpeg;*.png;*.bmp;*.gif;*.webp;*.mp4;*.avi;*.wmv;*.mov;*.mkv;*.m4v;*.flv;*.webm;*.ts|" +
        "Image Files (*.jpg;*.jpeg;*.png;*.bmp;*.gif;*.webp)|" +
        "*.jpg;*.jpeg;*.png;*.bmp;*.gif;*.webp|" +
        "Video Backgrounds (*.mp4;*.avi;*.wmv;*.mov;*.mkv;*.m4v;*.flv;*.webm;*.ts)|" +
        "*.mp4;*.avi;*.wmv;*.mov;*.mkv;*.m4v;*.flv;*.webm;*.ts|" +
        "All Files (*.*)|*.*";

    private static readonly HashSet<string> VideoExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".mp4", ".avi", ".wmv", ".mov", ".mkv", ".flv", ".m4v",
        ".mpg", ".mpeg", ".webm", ".ts", ".mts", ".m2ts"
    };

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    [return: System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.Bool)]
    private static extern bool EnableWindow(IntPtr hWnd, [System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.Bool)] bool bEnable);

    private readonly IDataService _dataService;
    private readonly BackgroundWindowViewModel _vm;
    private bool _allowClose;

    /// <summary>Returns true if user clicked OK and changed the selection/items.</summary>
    public bool Changed { get; private set; }

    /// <summary>True when the user confirmed the dialog with OK.</summary>
    public bool Accepted { get; private set; }

    /// <summary>The background chosen by the user when clicking OK.</summary>
    public BackgroundItem? SelectedBackground => _vm.SelectedBackground;

    /// <summary>True if user checked 'Preview Live Output'.</summary>
    public bool IsPreviewLiveOutputChecked => ChkPreviewLive.IsChecked == true;

    public BackgroundOptionsWindow(IDataService dataService, string previewText = "", string? currentBackground = null)
    {
        InitializeComponent();
        _dataService = dataService;

        _vm = new BackgroundWindowViewModel(dataService.GetBackgrounds(), previewText, currentBackground);
        DataContext = _vm;

        TxtPreviewContent.Text = string.IsNullOrWhiteSpace(previewText)
            ? "Lord You are beautiful,\nI raise my hands to You,\nNo one else can touch\nmy heart like You do."
            : previewText;

        // The window is reused between openings, so scroll to the selection every time it becomes visible.
        IsVisibleChanged += (s, e) =>
        {
            if (IsVisible && _vm.SelectedEntry != null)
            {
                Dispatcher.BeginInvoke(new Action(() =>
                {
                    var container = ThumbnailGrid.ItemContainerGenerator.ContainerFromItem(_vm.SelectedEntry) as FrameworkElement;
                    container?.BringIntoView();
                }), System.Windows.Threading.DispatcherPriority.Loaded);
            }
        };

        PreviewKeyDown += OnWindowPreviewKeyDown;
    }

    /// <summary>
    /// Resets the (reused) window for a new opening. The thumbnail grid is only rebuilt when the
    /// background list actually changed, so reopening does not recreate the visual tree.
    /// </summary>
    public void Prepare(string previewText, string? currentBackground)
    {
        _vm.SyncWith(_dataService.GetBackgrounds(), currentBackground);
        TxtPreviewContent.Text = string.IsNullOrWhiteSpace(previewText)
            ? "Lord You are beautiful,\nI raise my hands to You,\nNo one else can touch\nmy heart like You do."
            : previewText;
        ChkPreviewLive.IsChecked = false;
        Accepted = false;
        Changed = false;
    }

    /// <summary>Builds the visual tree ahead of time (hidden) so the first opening is fast too.</summary>
    public void PreLayout()
    {
        try
        {
            var size = new Size(Width, Height);
            Measure(size);
            Arrange(new Rect(size));
            UpdateLayout();
        }
        catch { }
    }

    /// <summary>
    /// Shows the window modally and returns true when the user pressed OK. The window is hidden, not closed,
    /// so the same instance can be shown again instantly.
    /// </summary>
    public bool ShowModal(Window owner)
    {
        Accepted = false;
        var ownerHandle = new System.Windows.Interop.WindowInteropHelper(owner).Handle;
        var frame = new System.Windows.Threading.DispatcherFrame();
        void OnVisibleChanged(object? s, DependencyPropertyChangedEventArgs e)
        {
            if (!IsVisible) frame.Continue = false;
        }

        IsVisibleChanged += OnVisibleChanged;
        try
        {
            if (ownerHandle != IntPtr.Zero) EnableWindow(ownerHandle, false);
            Show();
            Activate();
            System.Windows.Threading.Dispatcher.PushFrame(frame);
        }
        finally
        {
            IsVisibleChanged -= OnVisibleChanged;
            if (ownerHandle != IntPtr.Zero) EnableWindow(ownerHandle, true);
            owner.Activate();
        }
        return Accepted;
    }

    /// <summary>Really closes the window (used when the application shuts down).</summary>
    public void CloseForReal()
    {
        _allowClose = true;
        Close();
    }

    protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
    {
        // Closing via the title bar only hides the window so it can be reused.
        // When the owner is going away (application shutdown), let the window close normally.
        if (!_allowClose && Owner != null && Owner.IsVisible)
        {
            e.Cancel = true;
            Hide();
            return;
        }
        base.OnClosing(e);
    }

    private void OnWindowPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key is Key.Delete or Key.Back && _vm.SelectedEntry != null)
        {
            _vm.DeleteSelected();
            e.Handled = true;
        }
    }

    private void OnThumbnailClick(object sender, MouseButtonEventArgs e)
    {
        if (sender is FrameworkElement fe && fe.DataContext is BackgroundEntry entry)
        {
            _vm.Select(entry);
        }
    }

    private void OnAddClick(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog
        {
            Title = "Add Background",
            Filter = MediaFilter,
            Multiselect = false
        };
        if (dlg.ShowDialog(this) == true)
        {
            _vm.AddFile(dlg.FileName);
        }
    }

    private void OnAddMultipleClick(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog
        {
            Title = "Add Multiple Backgrounds",
            Filter = MediaFilter,
            Multiselect = true
        };
        if (dlg.ShowDialog(this) == true)
        {
            foreach (var f in dlg.FileNames)
            {
                _vm.AddFile(f);
            }
        }
    }

    private void OnDeleteClick(object sender, RoutedEventArgs e)
    {
        _vm.DeleteSelected();
    }

    private void OnOkClick(object sender, RoutedEventArgs e)
    {
        // Commit background changes back to data service (backgrounds.json)
        _dataService.SaveBackgrounds(_vm.BackgroundItems.Select(b => b.BackgroundItem));

        // Orphan cleanup walks the thumbnail folder, so keep it off the UI thread.
        var activeMedia = _dataService.GetMediaItems().Select(m => m.FilePath).ToList();
        var activeBackgrounds = _vm.BackgroundItems.Select(b => b.FilePath).ToList();
        _ = System.Threading.Tasks.Task.Run(() =>
        {
            try { ThumbnailService.CleanupOrphanedThumbnails(activeMedia.Concat(activeBackgrounds)); }
            catch { }
        });

        Changed = true;
        Accepted = true;
        Hide();
    }

    private void OnCancelClick(object sender, RoutedEventArgs e)
    {
        Accepted = false;
        Hide();
    }

    public static BackgroundType DetectType(string path)
    {
        var ext = Path.GetExtension(path);
        return VideoExtensions.Contains(ext) ? BackgroundType.Video : BackgroundType.Image;
    }
}

// ─── ViewModel for the window ────────────────────────────────────────────────
public class BackgroundWindowViewModel : ViewModelBase
{
    private BackgroundEntry? _selected;
    private readonly string _previewText;

    public ObservableCollection<BackgroundEntry> BackgroundItems { get; } = new();

    public BackgroundEntry? SelectedEntry
    {
        get => _selected;
        private set => SetProperty(ref _selected, value);
    }

    /// <summary>The BackgroundItem of the currently selected thumbnail, or null.</summary>
    public BackgroundItem? SelectedBackground => _selected?.BackgroundItem;

    public bool HasSelectedBackground => _selected != null;
    public bool HasItems => BackgroundItems.Count > 0;
    public bool IsSelectedVideo => _selected?.IsVideo ?? false;

    public BackgroundWindowViewModel(IEnumerable<BackgroundItem> existing, string previewText, string? currentBackground = null)
    {
        _previewText = previewText;
        foreach (var b in existing)
        {
            BackgroundItems.Add(new BackgroundEntry(b));
        }

        SelectCurrent(currentBackground);
    }

    /// <summary>
    /// Makes the entries match the data service. The grid is rebuilt only when the list differs
    /// (same BackgroundItem instances in the same order means nothing changed).
    /// </summary>
    public void SyncWith(IEnumerable<BackgroundItem> existing, string? currentBackground)
    {
        var list = existing.ToList();
        bool same = list.Count == BackgroundItems.Count;
        for (int i = 0; same && i < list.Count; i++)
        {
            same = ReferenceEquals(list[i], BackgroundItems[i].BackgroundItem);
        }

        if (!same)
        {
            BackgroundItems.Clear();
            foreach (var b in list)
            {
                BackgroundItems.Add(new BackgroundEntry(b));
            }
            OnPropertyChanged(nameof(HasItems));
        }

        SelectCurrent(currentBackground);
    }

    private void SelectCurrent(string? currentBackground)
    {
        BackgroundEntry? match = null;
        if (!string.IsNullOrWhiteSpace(currentBackground))
        {
            match = BackgroundItems.FirstOrDefault(b =>
                !string.IsNullOrWhiteSpace(b.BackgroundItem.FilePath) &&
                (string.Equals(b.BackgroundItem.FilePath, currentBackground, StringComparison.OrdinalIgnoreCase) ||
                 string.Equals(Path.GetFileName(b.BackgroundItem.FilePath), Path.GetFileName(currentBackground), StringComparison.OrdinalIgnoreCase)))
                ?? BackgroundItems.FirstOrDefault(b =>
                !string.IsNullOrWhiteSpace(b.BackgroundItem.HexColor) &&
                string.Equals(b.BackgroundItem.HexColor, currentBackground, StringComparison.OrdinalIgnoreCase));
        }

        if (match != null)
        {
            Select(match);
        }
        else if (BackgroundItems.Count > 0)
        {
            Select(BackgroundItems[0]);
        }
    }

    public void Select(BackgroundEntry entry)
    {
        foreach (var e in BackgroundItems) e.IsSelected = false;
        entry.IsSelected = true;
        SelectedEntry = entry;
        OnPropertyChanged(nameof(SelectedBackground));
        OnPropertyChanged(nameof(HasSelectedBackground));
        OnPropertyChanged(nameof(IsSelectedVideo));
    }

    public void AddFile(string path)
    {
        var item = new BackgroundItem
        {
            Name = Path.GetFileNameWithoutExtension(path),
            FilePath = path,
            Type = BackgroundOptionsWindow.DetectType(path),
            HexColor = string.Empty
        };
        var entry = new BackgroundEntry(item);
        BackgroundItems.Add(entry);
        OnPropertyChanged(nameof(HasItems));
        Select(entry);
    }

    public void DeleteSelected()
    {
        if (_selected == null) return;
        var filePath = _selected.FilePath;
        if (!string.IsNullOrWhiteSpace(filePath))
        {
            ThumbnailService.DeleteThumbnail(filePath);
        }
        int idx = BackgroundItems.IndexOf(_selected);
        BackgroundItems.Remove(_selected);
        OnPropertyChanged(nameof(HasItems));
        SelectedEntry = null;
        OnPropertyChanged(nameof(SelectedBackground));
        OnPropertyChanged(nameof(HasSelectedBackground));

        // Auto-select adjacent item
        if (BackgroundItems.Count > 0)
        {
            Select(BackgroundItems[Math.Clamp(idx, 0, BackgroundItems.Count - 1)]);
        }
    }
}
