using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Windowing;
using WinRT.Interop;
using Windows.UI;
using Microsoft.UI.Xaml.Media;
using System.IO;
using System.Runtime.InteropServices;
using System.Diagnostics;

namespace VanaportalPatcher;

public sealed partial class MainWindow : Window
{
    private const int GwlStyle = -16;
    private const int WsSysMenu = 0x00080000;
    private const int WsMinimizeBox = 0x00020000;
    private const int WsMaximizeBox = 0x00010000;
    private const int WsCaption = 0x00C00000;
    private const int SwpNoSize = 0x0001;
    private const int SwpNoMove = 0x0002;
    private const int SwpNoZOrder = 0x0004;
    private const int SwpNoActivate = 0x0010;
    private const int SwpFrameChanged = 0x0020;

    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW", SetLastError = true)]
    private static extern IntPtr GetWindowLongPtr(IntPtr hWnd, int index);
    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW", SetLastError = true)]
    private static extern IntPtr SetWindowLongPtr(IntPtr hWnd, int index, IntPtr value);
    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool SetWindowPos(IntPtr hWnd, IntPtr insertAfter, int x, int y, int cx, int cy, uint flags);

    private readonly PatchService _service = new();
    private IReadOnlyList<DownloadItem> _items = [];
    private DownloadItem? _selected;
    private string? _gamePath;
    private string? _archivePath;
    private FileSystemWatcher? _downloadWatcher;
    private ElementTheme _theme = ElementTheme.Default;
    private readonly string _settingsPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "VanaPortal", "Patcher", "settings.ini");

    public MainWindow()
    {
        InitializeComponent();
        _theme = LoadTheme();
        if (_theme == ElementTheme.Default) _theme = Root.ActualTheme;
        if (Content is FrameworkElement root) root.RequestedTheme = _theme;
        SetupDownloadWatcher();
        Activated += ApplyWindowTheme;
        UpdateThemeToggle();
        ApplyNativeTitleBarTheme();
        RefreshInstall();
        _ = LoadManifestAsync();
    }

    private GameRegion? _detectedRegion;
    private string? SelectedId => _detectedRegion switch { GameRegion.Japan => "ffxi-jp", GameRegion.UnitedStates => "ffxi-us", GameRegion.Europe => "ffxi-eu", _ => null };

    private async Task LoadManifestAsync()
    {
        SetBusy(true);
        try
        {
            _items = await _service.GetAvailableAsync(CancellationToken.None);
            UpdateSelection();
            StatusText.Text = "Latest download information loaded.";
        }
        catch (Exception ex) { SetStatus($"Could not load the downloads manifest: {ex.Message}"); PatchNameText.Text = "Update information unavailable"; PatchVersionText.Text = "Version —"; PatchSizeText.Text = "Size: —"; }
        finally { SetBusy(false); }
    }

    private void UpdateSelection()
    {
        _selected = SelectedId is { } id ? _items.FirstOrDefault(x => x.Id.Equals(id, StringComparison.OrdinalIgnoreCase)) : null;
        if (_selected is null)
        {
            PatchNameText.Text = _detectedRegion is null ? "FFXI installation not detected" : "No update available";
            PatchVersionText.Text = _detectedRegion is null ? "Install PlayOnline and FFXI, then restart the patcher." : "Try again later.";
            PatchSizeText.Text = "Size: —"; DownloadButton.IsEnabled = false; InstallButton.IsEnabled = false; return;
        }
        PatchNameText.Text = GetDisplayUpdateName(_selected);
        PatchVersionText.Text = $"Version {GetVersion(_selected)}";
        PatchSizeText.Text = $"Size: {FormatBytes(_selected.SizeBytes)}";
        _archivePath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "VanaPortal", "Patcher", "downloads", Path.GetFileName(_selected.Filename));
        RefreshDownloadedState();
    }

    private void RefreshDownloadedState()
    {
        var archiveExists = _archivePath is not null && File.Exists(_archivePath);
        DownloadButton.IsEnabled = _selected is not null && !archiveExists;
        DownloadLocationText.Text = archiveExists ? $"Downloaded to: {_archivePath}" : string.Empty;
        DownloadLocationText.Visibility = archiveExists ? Visibility.Visible : Visibility.Collapsed;
        InstallButton.IsEnabled = archiveExists && _gamePath is not null;
    }

    private void SetupDownloadWatcher()
    {
        var directory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "VanaPortal", "Patcher", "downloads");
        Directory.CreateDirectory(directory);
        _downloadWatcher = new FileSystemWatcher(directory) { NotifyFilter = NotifyFilters.FileName | NotifyFilters.Size | NotifyFilters.LastWrite, EnableRaisingEvents = true };
        FileSystemEventHandler changed = (_, _) => DispatcherQueue.TryEnqueue(RefreshDownloadedState);
        RenamedEventHandler renamed = (_, _) => DispatcherQueue.TryEnqueue(RefreshDownloadedState);
        _downloadWatcher.Deleted += changed;
        _downloadWatcher.Created += changed;
        _downloadWatcher.Changed += changed;
        _downloadWatcher.Renamed += renamed;
    }

    private static string GetDisplayUpdateName(DownloadItem item)
    {
        var dateCode = System.Text.RegularExpressions.Regex.Match(item.Filename, @"(?<!\d)(\d{6})(?=_)\d*");
        if (dateCode.Success && DateTime.TryParseExact(dateCode.Groups[1].Value, "yyMMdd", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var date))
            return $"FFXI {date.ToString("MMMM, yyyy", System.Globalization.CultureInfo.InvariantCulture)}";
        var nameMatch = System.Text.RegularExpressions.Regex.Match(item.Name, @"\(([^)]+)\)");
        if (nameMatch.Success && DateTime.TryParse(nameMatch.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture, out date))
            return $"FFXI {date.ToString("MMMM, yyyy", System.Globalization.CultureInfo.InvariantCulture)}";
        return "FFXI Update";
    }

    private static string GetVersion(DownloadItem item)
    {
        var match = System.Text.RegularExpressions.Regex.Match(item.Filename, @"(\d{6,}_\d+)(?=\.zip$)", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        return match.Success ? match.Groups[1].Value : "—";
    }

    private void RefreshInstall()
    {
        var detected = GameInstallLocator.FindFromRegistry();
        _gamePath = detected?.Path;
        _detectedRegion = detected?.Region;
        InstallPathText.Text = detected?.Path ?? "FFXI installation not found in the PlayOnline registry";
        if (_items.Count > 0) UpdateSelection();
        RefreshDownloadedState();
    }

    private void ThemeToggle_Click(object sender, RoutedEventArgs e)
    {
        _theme = _theme == ElementTheme.Dark ? ElementTheme.Light : ElementTheme.Dark;
        if (Content is FrameworkElement root) root.RequestedTheme = _theme;
        Directory.CreateDirectory(Path.GetDirectoryName(_settingsPath)!);
        File.WriteAllText(_settingsPath, _theme.ToString());
        UpdateThemeToggle();
        ApplyNativeTitleBarTheme();
    }

    private void UpdateThemeToggle()
    {
        var dark = _theme == ElementTheme.Dark;
        ThemeIcon.Glyph = dark ? "\uE706" : "\uE708";
        ThemeLabel.Text = dark ? "Light mode" : "Dark mode";
        ToolTipService.SetToolTip(ThemeToggle, dark ? "Switch to light mode" : "Switch to dark mode");
    }

    private void ApplyWindowTheme(object sender, WindowActivatedEventArgs args)
    {
        if (args.WindowActivationState == WindowActivationState.Deactivated) return;
        Activated -= ApplyWindowTheme;
        var windowId = Microsoft.UI.Win32Interop.GetWindowIdFromWindow(WindowNative.GetWindowHandle(this));
        var hwnd = WindowNative.GetWindowHandle(this);
        var appWindow = AppWindow.GetFromWindowId(windowId);
        var iconPath = Path.Combine(AppContext.BaseDirectory, "Assets", "icon.ico");
        if (File.Exists(iconPath)) appWindow?.SetIcon(iconPath);
        if (appWindow is not null)
        {
            appWindow.Resize(new Windows.Graphics.SizeInt32(760, 640));
        }
        HideTitleBarIcon(hwnd);
        ApplyNativeTitleBarTheme();
    }

    private static void HideTitleBarIcon(IntPtr hwnd)
    {
        // Keep the caption and taskbar identity, but remove the system-menu style that displays
        // the title-bar icon. The executable and AppWindow icons remain assigned for the taskbar.
        var style = GetWindowLongPtr(hwnd, GwlStyle).ToInt64();
        style &= ~(WsSysMenu | WsMinimizeBox | WsMaximizeBox);
        style |= WsCaption;
        SetWindowLongPtr(hwnd, GwlStyle, new IntPtr(style));
        SetWindowPos(hwnd, IntPtr.Zero, 0, 0, 0, 0, SwpNoMove | SwpNoSize | SwpNoZOrder | SwpNoActivate | SwpFrameChanged);
    }

    private void ApplyNativeTitleBarTheme()
    {
        var id = Microsoft.UI.Win32Interop.GetWindowIdFromWindow(WindowNative.GetWindowHandle(this));
        var bar = AppWindow.GetFromWindowId(id)?.TitleBar;
        if (bar is null) return;
        var dark = _theme == ElementTheme.Dark || (_theme == ElementTheme.Default && (Root.ActualTheme == ElementTheme.Dark || Application.Current.RequestedTheme == ApplicationTheme.Dark));
        var background = dark ? Color.FromArgb(255, 32, 32, 32) : Color.FromArgb(255, 243, 243, 243);
        var foreground = dark ? Color.FromArgb(255, 255, 255, 255) : Color.FromArgb(255, 26, 26, 26);
        var hover = dark ? Color.FromArgb(255, 64, 64, 64) : Color.FromArgb(255, 229, 229, 229);
        var pressed = dark ? Color.FromArgb(255, 80, 80, 80) : Color.FromArgb(255, 210, 210, 210);
        bar.BackgroundColor = background; bar.ForegroundColor = foreground;
        bar.ButtonBackgroundColor = background; bar.ButtonForegroundColor = foreground;
        bar.ButtonHoverBackgroundColor = hover; bar.ButtonHoverForegroundColor = foreground;
        bar.ButtonPressedBackgroundColor = pressed; bar.ButtonPressedForegroundColor = foreground;
        bar.InactiveBackgroundColor = background; bar.InactiveForegroundColor = foreground;
        bar.ButtonInactiveBackgroundColor = background; bar.ButtonInactiveForegroundColor = foreground;
    }

    private ElementTheme LoadTheme()
    {
        try { return Enum.TryParse<ElementTheme>(File.ReadAllText(_settingsPath).Trim(), out var theme) ? theme : ElementTheme.Default; }
        catch { return ElementTheme.Default; }
    }

    private async void Download_Click(object sender, RoutedEventArgs e)
    {
        if (_selected is null) return;
        SetBusy(true); TaskProgress.Visibility = Visibility.Visible; TaskProgress.Value = 0;
        SetStatus("Connecting to the download server…");
        try
        {
            var progress = new Progress<double>(p =>
            {
                if (p == -1) { TaskProgress.IsIndeterminate = true; SetStatus("Downloading update… size not reported by server."); }
                else if (p == -2) { TaskProgress.IsIndeterminate = true; SetStatus("Download complete. Verifying SHA-256 checksum…"); }
                else { TaskProgress.IsIndeterminate = false; TaskProgress.Value = Math.Clamp(p, 0, 1) * 100; SetStatus($"Downloading update… {TaskProgress.Value:0}%"); }
            });
            _archivePath = await _service.DownloadAsync(_selected, progress, CancellationToken.None);
            TaskProgress.Value = 100; SetStatus("Download complete. Checksum verified; ready to install.");
            UpdateSelection();
        }
        catch (Exception ex) { SetStatus($"Download failed: {DescribeDownloadError(ex)}"); }
        finally { TaskProgress.IsIndeterminate = false; TaskProgress.Visibility = Visibility.Collapsed; SetBusy(false); }
    }

    private async void Install_Click(object sender, RoutedEventArgs e)
    {
        if (_selected is null || _archivePath is null || _gamePath is null) return;
        var dialog = new ContentDialog { XamlRoot = Root.XamlRoot, Title = "Install version update?", Content = $"Update files will be copied into:\n{_gamePath}\nExisting files with matching names will be replaced.", PrimaryButtonText = "Install update", CloseButtonText = "Cancel", DefaultButton = ContentDialogButton.Primary };
        if (await dialog.ShowAsync() != ContentDialogResult.Primary) return;
        SetBusy(true);
        try
        {
            SetStatus("Waiting for Windows administrator approval…");
            var start = new ProcessStartInfo
            {
                FileName = Environment.ProcessPath ?? Path.Combine(AppContext.BaseDirectory, "VanaportalPatcher.exe"),
                Verb = "runas",
                UseShellExecute = true,
                WindowStyle = ProcessWindowStyle.Hidden
            };
            start.ArgumentList.Add("--elevated-install");
            start.ArgumentList.Add(Path.GetFullPath(_archivePath));
            start.ArgumentList.Add(Path.GetFullPath(_gamePath));
            using var elevated = Process.Start(start);
            if (elevated is null) throw new InvalidOperationException("Windows could not start the elevated installer.");
            await elevated.WaitForExitAsync();
            var helperLog = Path.Combine(Path.GetTempPath(), "VanaportalPatcher-install.log");
            var helperResult = File.Exists(helperLog) ? File.ReadAllText(helperLog) : string.Empty;
            if (elevated.ExitCode == 0)
            {
                try
                {
                    File.Delete(_archivePath);
                    SetStatus("Version update installed successfully. Closing…");
                    await Task.Delay(500);
                    Close();
                }
                catch (Exception cleanupError)
                {
                    SetStatus($"Version update installed, but the downloaded archive could not be deleted: {cleanupError.Message}");
                }
            }
            else SetStatus($"Elevated installation failed: {helperResult.Trim()}");
        }
        catch (System.ComponentModel.Win32Exception ex) when (ex.NativeErrorCode == 1223) { SetStatus("Administrator approval was canceled. No files were installed."); }
        catch (Exception ex) { SetStatus($"Installation failed: {ex.Message}"); }
        finally { SetBusy(false); }
    }

    private void SetBusy(bool busy)
    {
        if (busy) { DownloadButton.IsEnabled = false; InstallButton.IsEnabled = false; }
        else RefreshDownloadedState();
    }
    private void SetStatus(string text)
    {
        StatusText.Text = text;
        var isError = text.Contains("failed", StringComparison.OrdinalIgnoreCase)
            || text.Contains("could not", StringComparison.OrdinalIgnoreCase)
            || text.Contains("denied", StringComparison.OrdinalIgnoreCase)
            || text.Contains("error", StringComparison.OrdinalIgnoreCase);
        CopyErrorButton.Visibility = isError ? Visibility.Visible : Visibility.Collapsed;
    }

    private async void CopyError_Click(object sender, RoutedEventArgs e)
    {
        var package = new Windows.ApplicationModel.DataTransfer.DataPackage();
        package.SetText(StatusText.Text);
        Windows.ApplicationModel.DataTransfer.Clipboard.SetContent(package);
        SetStatus(StatusText.Text + " (Copied)");
    }
    private static string DescribeDownloadError(Exception ex) => ex switch
    {
        TaskCanceledException => "The request timed out or was canceled. Check your connection and try again.",
        HttpRequestException { StatusCode: { } code } => $"The download server returned HTTP {(int)code} ({code}). Check the update URL or try again later.",
        HttpRequestException => $"Could not connect to the download server: {ex.Message}",
        InvalidDataException => ex.Message,
        IOException => $"Could not write the downloaded file: {ex.Message}",
        _ => ex.Message
    };
    private static string FormatBytes(long bytes) => bytes >= 1024L * 1024 * 1024 ? $"{bytes / (1024d * 1024 * 1024):0.0} GB" : $"{bytes / (1024d * 1024):0} MB";
}
