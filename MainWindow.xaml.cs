using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using ClaudeUsageHUD.Models;
using ClaudeUsageHUD.Services;
using Color = System.Windows.Media.Color;

namespace ClaudeUsageHUD;

public partial class MainWindow : Window
{
    private static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(60);
    private static readonly SolidColorBrush LabelBrush = new(Color.FromRgb(0xAA, 0xAA, 0xAA));
    private static readonly SolidColorBrush SeparatorBrush = new(Color.FromRgb(0x66, 0x66, 0x66));
    private static readonly SolidColorBrush ErrorBrush = new(Color.FromRgb(0xFF, 0x7A, 0x7A));

    private readonly AppConfig _config;
    private readonly UsageService _usageService = new();
    private readonly DispatcherTimer _pollTimer;
    private System.Windows.Forms.NotifyIcon? _trayIcon;
    private bool _isFetching;

    public MainWindow()
    {
        InitializeComponent();

        _config = AppConfig.Load();
        Left = _config.Left;
        Top = _config.Top;

        AutoStartMenuItem.IsChecked = AutoStart.IsEnabled();
        CreateTrayIcon();

        _pollTimer = new DispatcherTimer { Interval = PollInterval };
        _pollTimer.Tick += async (_, _) => await RefreshAsync();
        _pollTimer.Start();

        Closing += (_, _) =>
        {
            _config.Left = Left;
            _config.Top = Top;
            _config.Save();
            _trayIcon?.Dispose();
        };

        Loaded += async (_, _) => await RefreshAsync();
    }

    private async Task RefreshAsync()
    {
        if (_isFetching) return;
        _isFetching = true;

        try
        {
            var snapshot = await _usageService.FetchAsync();
            ApplySnapshot(snapshot);
        }
        catch (UsageFetchException ex)
        {
            ShowError(ex.Message);
        }
        catch (Exception ex)
        {
            ShowError($"Beklenmeyen hata: {ex.Message}");
        }
        finally
        {
            _isFetching = false;
        }
    }

    private void ApplySnapshot(UsageSnapshot snapshot)
    {
        var account = snapshot.Account;
        var tooltipParts = new[] { account.DisplayName, account.OrganizationName, account.SubscriptionType }
            .Where(s => !string.IsNullOrWhiteSpace(s));
        RootBorder.ToolTip = string.Join(" · ", tooltipParts);

        LineText.Inlines.Clear();

        var shortAccount = ShortAccountLabel(account.EmailAddress);
        if (shortAccount is not null)
        {
            LineText.Inlines.Add(new Run(shortAccount) { Foreground = LabelBrush, FontWeight = FontWeights.Bold });
            LineText.Inlines.Add(new Run("   |   ") { Foreground = SeparatorBrush });
        }

        AppendWindow("Oturum", snapshot.Session);
        LineText.Inlines.Add(new Run("   |   ") { Foreground = SeparatorBrush });
        AppendWindow("Hafta", snapshot.Week);
    }

    private static string? ShortAccountLabel(string? email)
    {
        if (string.IsNullOrWhiteSpace(email)) return null;

        var atIndex = email.IndexOf('@');
        if (atIndex < 0) return email;

        var local = email[..atIndex];
        var domain = email[(atIndex + 1)..];
        var dotIndex = domain.IndexOf('.');
        var shortDomain = dotIndex > 0 ? domain[..dotIndex] : domain;

        return $"{local}@{shortDomain}";
    }

    private void AppendWindow(string label, UsageWindow? window)
    {
        LineText.Inlines.Add(new Run($"{label} ") { Foreground = LabelBrush });

        if (window?.UtilizationPercent is not { } percent)
        {
            LineText.Inlines.Add(new Run("—") { Foreground = LabelBrush });
            return;
        }

        var clamped = Math.Clamp(percent, 0, 100);
        LineText.Inlines.Add(new Run($"%{clamped:0}")
        {
            Foreground = new SolidColorBrush(ColorForPercent(clamped)),
            FontWeight = FontWeights.Bold,
        });
    }

    private void ShowError(string message)
    {
        RootBorder.ToolTip = null;
        LineText.Inlines.Clear();
        LineText.Inlines.Add(new Run(message) { Foreground = ErrorBrush });
    }

    private static Color ColorForPercent(double percent) => percent switch
    {
        >= 90 => Color.FromRgb(0xFF, 0x3B, 0x30),
        >= 70 => Color.FromRgb(0xFF, 0xB0, 0x30),
        _ => Color.FromRgb(0x39, 0xFF, 0x14),
    };

    private void CreateTrayIcon()
    {
        _trayIcon = new System.Windows.Forms.NotifyIcon
        {
            Icon = System.Drawing.SystemIcons.Information,
            Visible = true,
            Text = "ClaudeUsageHUD",
        };

        var menu = new System.Windows.Forms.ContextMenuStrip();
        menu.Items.Add("Şimdi Yenile", null, async (_, _) => await RefreshAsync());

        var autoStartItem = new System.Windows.Forms.ToolStripMenuItem("Başlangıçta Aç")
        {
            CheckOnClick = true,
            Checked = AutoStart.IsEnabled(),
        };
        autoStartItem.CheckedChanged += (_, _) =>
        {
            if (autoStartItem.Checked) AutoStart.Enable();
            else AutoStart.Disable();
        };
        menu.Items.Add(autoStartItem);

        menu.Items.Add(new System.Windows.Forms.ToolStripSeparator());
        menu.Items.Add("Çıkış", null, (_, _) => System.Windows.Application.Current.Shutdown());

        _trayIcon.ContextMenuStrip = menu;
    }

    private void Border_MouseLeftButtonDown(object sender, MouseButtonEventArgs e) => DragMove();

    private async void RefreshMenuItem_Click(object sender, RoutedEventArgs e) => await RefreshAsync();

    private void AutoStartMenuItem_Click(object sender, RoutedEventArgs e)
    {
        if (AutoStartMenuItem.IsChecked) AutoStart.Enable();
        else AutoStart.Disable();
    }

    private void ExitMenuItem_Click(object sender, RoutedEventArgs e) => System.Windows.Application.Current.Shutdown();
}
