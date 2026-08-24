using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using ClaudeUsageHUD.Models;
using ClaudeUsageHUD.Services;
using Color = System.Windows.Media.Color;

namespace ClaudeUsageHUD;

public partial class MainWindow : Window
{
    private const double BarTrackWidth = 202;
    private static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(60);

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
            StatusText.Text = ex.Message;
        }
        catch (Exception ex)
        {
            StatusText.Text = $"Beklenmeyen hata: {ex.Message}";
        }
        finally
        {
            _isFetching = false;
        }
    }

    private void ApplySnapshot(UsageSnapshot snapshot)
    {
        StatusText.Text = "";

        var account = snapshot.Account;
        AccountText.Text = account.DisplayName ?? "Claude Code";
        var orgAndPlan = string.Join(" · ", new[] { account.OrganizationName, account.SubscriptionType }
            .Where(s => !string.IsNullOrWhiteSpace(s)));
        PlanText.Text = orgAndPlan;

        ApplyWindow(snapshot.Session, SessionPercentText, SessionBarFill, SessionResetText);
        ApplyWindow(snapshot.Week, WeekPercentText, WeekBarFill, WeekResetText);
    }

    private static void ApplyWindow(UsageWindow? window, System.Windows.Controls.TextBlock percentText,
        Border barFill, System.Windows.Controls.TextBlock resetText)
    {
        if (window?.UtilizationPercent is not { } percent)
        {
            percentText.Text = "—";
            barFill.Width = 0;
            resetText.Text = "";
            return;
        }

        var clamped = Math.Clamp(percent, 0, 100);
        percentText.Text = $"%{clamped:0}";
        barFill.Width = BarTrackWidth * clamped / 100.0;
        barFill.Background = new SolidColorBrush(ColorForPercent(clamped));
        resetText.Text = window.ResetsAt is { } resetsAt
            ? $"sıfırlanır: {FormatRelative(resetsAt)}"
            : "";
    }

    private static Color ColorForPercent(double percent) => percent switch
    {
        >= 90 => Color.FromRgb(0xFF, 0x3B, 0x30),
        >= 70 => Color.FromRgb(0xFF, 0xB0, 0x30),
        _ => Color.FromRgb(0x39, 0xFF, 0x14),
    };

    private static string FormatRelative(DateTimeOffset target)
    {
        var diff = target - DateTimeOffset.Now;
        if (diff <= TimeSpan.Zero) return "az önce";

        if (diff.TotalHours < 1)
            return $"{diff.Minutes}dk sonra";

        if (diff.TotalDays < 1)
            return $"{diff.Hours}sa {diff.Minutes}dk sonra";

        return $"{diff.Days}g {diff.Hours}sa sonra";
    }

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
