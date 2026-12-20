using System.IO;
using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Runtime.InteropServices;
using System.ComponentModel;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Ellipse = System.Windows.Shapes.Ellipse;
using System.Windows.Threading;

namespace TheEntity;

public sealed class App : Application
{
    [STAThread]
    public static void Main()
    {
        try
        {
            var app = new App();
            app.DispatcherUnhandledException += (_, args) =>
            {
                WriteStartupError(args.Exception);
                MessageBox.Show(
                    "The Entity encountered an unexpected error. A diagnostic log was saved to:\n" +
                    GetStartupLogPath() + "\n\n" + args.Exception.Message,
                    "THE ENTITY — ERROR",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
                args.Handled = true;
            };
            app.Run(new MainWindow());
        }
        catch (Exception ex)
        {
            WriteStartupError(ex);
            try
            {
                MessageBox.Show(
                    "The Entity could not start. A diagnostic log was saved to:\n" +
                    GetStartupLogPath() + "\n\n" + ex,
                    "THE ENTITY — STARTUP FAILED",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
            catch
            {
                // If WPF cannot display a dialog, retain the diagnostic log.
            }
        }
    }

    private static string GetStartupLogPath() =>
        Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "TheEntity",
            "startup-error.log");

    private static void WriteStartupError(Exception exception)
    {
        try
        {
            var path = GetStartupLogPath();
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.AppendAllText(
                path,
                $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] STARTUP/UNHANDLED ERROR{Environment.NewLine}{exception}{Environment.NewLine}{new string('-', 72)}{Environment.NewLine}");
        }
        catch
        {
            // Never allow diagnostic logging to cause another startup failure.
        }
    }
}

public sealed class MainWindow : Window
{
    private readonly TextBox hostBox = new() { Text = "127.0.0.1", Width = 150 };
    private readonly TextBox portBox = new() { Text = "4455", Width = 85 };
    private readonly PasswordBox passwordBox = new() { Width = 220 };
    private readonly TextBox sceneBox = new() { Text = "Audio/Video", Width = 180 };
    private readonly TextBox sourceBox = new() { Text = "Avermedia", Width = 180 };
    private readonly TextBox streamerBotHostBox = new() { Text = "127.0.0.1", Width = 150 };
    private readonly TextBox streamerBotPortBox = new() { Text = "8080", Width = 85 };
    private readonly PasswordBox streamerBotPasswordBox = new() { Width = 220 };
    private readonly PasswordBox discordWebhookBox = new() { Width = 360 };
    private readonly TextBox matchMessageBox = new() { Height = 52, AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
    private readonly TextBox streamMessageBox = new() { Height = 52, AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
    private bool loadingSettings;
    private readonly TextBox manualAdjustmentBox = new() { Width = 130, Text = "0" };
    private readonly Ellipse streamerBotLight = new() { Width = 12, Height = 12, Fill = Brushes.Red, VerticalAlignment = VerticalAlignment.Center };
    private readonly Ellipse obsLight = new() { Width = 12, Height = 12, Fill = Brushes.Red, VerticalAlignment = VerticalAlignment.Center };
    private readonly Ellipse monitoringLight = new() { Width = 12, Height = 12, Fill = Brushes.Red, VerticalAlignment = VerticalAlignment.Center };
    private readonly DispatcherTimer connectionStatusTimer = new() { Interval = TimeSpan.FromMilliseconds(400) };
    private readonly Button connectStreamerBotButton = new() { Content = "CONNECT STREAMER.BOT", Padding = new Thickness(12, 8, 12, 8), Margin = new Thickness(0, 6, 8, 6) };
    private readonly Button testDiscordWebhookButton = new() { Content = "TEST DISCORD WEBHOOK", Padding = new Thickness(12, 8, 12, 8), Margin = new Thickness(0, 6, 8, 6) };
    private readonly Button resetSessionButton = new() { Content = "CLEAR STREAM TOTAL", Padding = new Thickness(12, 8, 12, 8), Margin = new Thickness(0, 6, 8, 6) };
    private readonly TextBlock sessionTotalText = new() { Text = "STREAM BLOODPOINTS: 0", Foreground = Brushes.LightPink, FontSize = 17, FontWeight = FontWeights.Bold };
    private readonly TextBlock baselineText = new() { Text = "WALLET BASELINE: NOT SET", Foreground = Brushes.Gold, FontSize = 14, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 2, 0, 0) };
    private readonly ListBox matchHistoryList = new()
    {
        Height = 155,
        Margin = new Thickness(0, 5, 0, 12),
        Background = new SolidColorBrush(Color.FromRgb(22, 22, 28)),
        Foreground = Brushes.White,
        BorderBrush = new SolidColorBrush(Color.FromRgb(75, 35, 42)),
        BorderThickness = new Thickness(1),
        FontSize = 12
    };
    private readonly BloodpointSession bloodpointSession = new();
    private readonly SemaphoreSlim announceGate = new(1, 1);
    private StreamerBotClient? streamerBot;
    private bool streamerBotConnected;
    private readonly TextBlock status = new() { Text = "NOT CONNECTED", Foreground = Brushes.Orange, FontSize = 14, FontWeight = FontWeights.Bold };
    private readonly TextBlock detail = new() { Text = "Connect to OBS, then capture a test frame.", Foreground = Brushes.LightGray, TextWrapping = TextWrapping.Wrap };
    private readonly TextBlock resultText = new() { Text = "BLOODPOINTS GAINED: —", Foreground = Brushes.White, FontSize = 16, FontWeight = FontWeights.Bold, TextWrapping = TextWrapping.Wrap };
    private readonly Image preview = new() { Stretch = Stretch.Uniform, MaxHeight = 340 };
    private readonly Button connectButton = new() { Content = "CONNECT TO OBS", Padding = new Thickness(16, 9, 16, 9), Margin = new Thickness(0, 8, 8, 8) };
    private readonly Button captureButton = new() { Content = "CAPTURE + ANALYZE", Padding = new Thickness(16, 9, 16, 9), Margin = new Thickness(0, 8, 8, 8), IsEnabled = false };
    private readonly Button autoMonitorButton = new() { Content = "START AUTO MONITORING", Padding = new Thickness(16, 9, 16, 9), Margin = new Thickness(0, 8, 8, 8), IsEnabled = false };
    private CancellationTokenSource? monitorCts;
    private Task? monitorTask;
    private int consecutiveWalletFrames;
    private int? candidateWalletBalance;
    private bool? candidateWalletIsResultsScreen;
    private ObsClient? obs;
    private DbdResultAnalyzer? analyzer;
    private byte[]? lastScreenshotBytes;
    private string? ocrInitializationError;
    public MainWindow()
    {
        Title = "THE ENTITY — DBD TRACKER";
        Width = 940;
        Height = 850;
        MinWidth = 720;
        MinHeight = 650;
        Background = new SolidColorBrush(Color.FromRgb(13, 13, 17));
        Foreground = Brushes.White;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;

        LoadSavedSettings();

        try
        {
            analyzer = new DbdResultAnalyzer();
            if (bloodpointSession.LastConfirmedWalletBalance is int savedWallet)
                analyzer.CommitWalletBalance(savedWallet);
        }
        catch (Exception ex)
        {
            ocrInitializationError = ex.ToString();
            detail.Text = "OCR INITIALIZATION FAILED: " + ex.Message;
            resultText.Text = "OCR INITIALIZATION FAILED — see diagnostic details after capture.";
        }

        var root = new StackPanel { Margin = new Thickness(22) };
        root.Children.Add(new TextBlock { Text = "THE ENTITY", FontSize = 30, FontWeight = FontWeights.Bold, Foreground = Brushes.White });
        root.Children.Add(new TextBlock { Text = "DEAD BY DAYLIGHT  /  MATCH BLOODPOINTS TRACKER", FontSize = 12, Foreground = Brushes.IndianRed, Margin = new Thickness(0, 0, 0, 10) });

        var connectionIndicators = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 16) };
        AddStatusIndicator(connectionIndicators, "STREAMER.BOT", streamerBotLight);
        AddStatusIndicator(connectionIndicators, "OBS", obsLight);
        AddStatusIndicator(connectionIndicators, "AUTO MONITORING", monitoringLight);
        root.Children.Add(connectionIndicators);

        var settings = new Grid { Margin = new Thickness(0, 0, 0, 6) };
        settings.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Auto) });
        settings.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        AddField(settings, 0, "OBS HOST", hostBox);
        AddField(settings, 1, "PORT", portBox);
        root.Children.Add(settings);

        var passwordRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 5, 0, 5) };
        passwordRow.Children.Add(FieldLabel("WEBSOCKET PASSWORD"));
        passwordRow.Children.Add(passwordBox);
        root.Children.Add(passwordRow);

        var sourceGrid = new Grid { Margin = new Thickness(0, 4, 0, 4) };
        sourceGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        sourceGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        AddField(sourceGrid, 0, "OBS SCENE (REFERENCE)", sceneBox);
        AddField(sourceGrid, 1, "CAPTURE SOURCE NAME", sourceBox);
        root.Children.Add(sourceGrid);

        root.Children.Add(new TextBlock { Text = "STREAMER.BOT CONNECTION", Foreground = Brushes.IndianRed, FontSize = 12, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 14, 0, 6) });
        var sbGrid = new Grid { Margin = new Thickness(0, 0, 0, 4) };
        sbGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        sbGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        AddField(sbGrid, 0, "WEBSOCKET HOST", streamerBotHostBox);
        AddField(sbGrid, 1, "WEBSOCKET PORT", streamerBotPortBox);
        root.Children.Add(sbGrid);
        var sbPasswordRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 4, 0, 4) };
        sbPasswordRow.Children.Add(FieldLabel("WEBSOCKET PASSWORD"));
        sbPasswordRow.Children.Add(streamerBotPasswordBox);
        root.Children.Add(sbPasswordRow);
        root.Children.Add(new TextBlock { Text = "CHAT MESSAGE SETTINGS", Foreground = Brushes.IndianRed, FontSize = 12, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 14, 0, 6) });
        var matchMessagePanel = new StackPanel { Margin = new Thickness(0, 2, 0, 6) };
        matchMessagePanel.Children.Add(new TextBlock { Text = "BLOODPOINTS GAIN ANNOUNCEMENT", Foreground = Brushes.Silver, FontSize = 10, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 0, 0, 4) });
        matchMessagePanel.Children.Add(matchMessageBox);
        root.Children.Add(matchMessagePanel);
        var streamMessagePanel = new StackPanel { Margin = new Thickness(0, 2, 0, 6) };
        streamMessagePanel.Children.Add(new TextBlock { Text = "FINAL STREAM TOTAL ANNOUNCEMENT", Foreground = Brushes.Silver, FontSize = 10, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 0, 0, 4) });
        streamMessagePanel.Children.Add(streamMessageBox);
        root.Children.Add(streamMessagePanel);
        root.Children.Add(new TextBlock { Text = "DISCORD FINAL STREAM ANNOUNCEMENT", Foreground = Brushes.IndianRed, FontSize = 12, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 14, 0, 6) });
        var discordWebhookPanel = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 2, 0, 6) };
        discordWebhookPanel.Children.Add(FieldLabel("DISCORD WEBHOOK URL"));
        discordWebhookPanel.Children.Add(discordWebhookBox);
        testDiscordWebhookButton.Click += async (_, _) => await TestDiscordWebhookAsync();
        discordWebhookPanel.Children.Add(testDiscordWebhookButton);
        root.Children.Add(discordWebhookPanel);
        root.Children.Add(new TextBlock { Text = "Leave the webhook URL blank to disable Discord announcements. The URL is stored encrypted in your local settings.", Foreground = Brushes.Gray, FontSize = 10, Margin = new Thickness(0, 0, 0, 8) });
        root.Children.Add(new TextBlock { Text = "Placeholders: {bloodpoints}, {total_bloodpoints}", Foreground = Brushes.Gray, FontSize = 10, Margin = new Thickness(0, 0, 0, 8) });

        connectStreamerBotButton.Click += async (_, _) => await ConnectStreamerBotAsync();
        resetSessionButton.Click += (_, _) => ResetStreamTotal();
        var sbButtons = new StackPanel { Orientation = Orientation.Horizontal };
        sbButtons.Children.Add(connectStreamerBotButton);
        sbButtons.Children.Add(resetSessionButton);
        root.Children.Add(sbButtons);
        root.Children.Add(sessionTotalText);
        root.Children.Add(baselineText);
        UpdateSessionTotal();
        UpdateBaselineText();

        root.Children.Add(new TextBlock { Text = "MANUAL BLOODPOINTS ADJUSTMENT", Foreground = Brushes.IndianRed, FontSize = 12, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 12, 0, 5) });
        var adjustmentPanel = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 6) };
        adjustmentPanel.Children.Add(manualAdjustmentBox);
        var addBloodpointsButton = new Button { Content = "ADD BLOODPOINTS", Padding = new Thickness(12, 7, 12, 7), Margin = new Thickness(8, 0, 8, 0) };
        var removeBloodpointsButton = new Button { Content = "REMOVE BLOODPOINTS", Padding = new Thickness(12, 7, 12, 7) };
        addBloodpointsButton.Click += async (_, _) => await ApplyManualAdjustmentAsync(add: true);
        removeBloodpointsButton.Click += async (_, _) => await ApplyManualAdjustmentAsync(add: false);
        adjustmentPanel.Children.Add(addBloodpointsButton);
        adjustmentPanel.Children.Add(removeBloodpointsButton);
        root.Children.Add(adjustmentPanel);
        root.Children.Add(new TextBlock { Text = "Enter a positive amount. Adjustments update the stream total and are announced in chat.", Foreground = Brushes.Gray, FontSize = 10, Margin = new Thickness(0, 0, 0, 6) });
        root.Children.Add(new TextBlock
        {
            Text = "RECENT MATCH HISTORY",
            Foreground = Brushes.IndianRed,
            FontSize = 12,
            FontWeight = FontWeights.Bold,
            Margin = new Thickness(0, 12, 0, 2)
        });
        root.Children.Add(matchHistoryList);
        RefreshMatchHistory();

        var buttons = new StackPanel { Orientation = Orientation.Horizontal };
        connectButton.Click += async (_, _) => await ConnectAsync();
        captureButton.Click += async (_, _) => await CaptureAsync();
        autoMonitorButton.Click += async (_, _) => await ToggleAutoMonitoringAsync();
        buttons.Children.Add(connectButton);
        buttons.Children.Add(captureButton);
        buttons.Children.Add(autoMonitorButton);
        root.Children.Add(buttons);

        root.Children.Add(status);
        detail.Margin = new Thickness(0, 7, 0, 12);
        root.Children.Add(detail);
        resultText.Margin = new Thickness(0, 8, 0, 8);
        root.Children.Add(resultText);

        var previewBorder = new Border
        {
            Background = new SolidColorBrush(Color.FromRgb(22, 22, 28)),
            BorderBrush = new SolidColorBrush(Color.FromRgb(75, 35, 42)),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(8),
            Child = preview
        };
        root.Children.Add(previewBorder);
        Content = new ScrollViewer { Content = root, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };

        connectionStatusTimer.Tick += (_, _) => UpdateConnectionLights();
        UpdateConnectionLights();
        connectionStatusTimer.Start();

        loadingSettings = false;
        hostBox.TextChanged += (_, _) => SaveSettings();
        portBox.TextChanged += (_, _) => SaveSettings();
        passwordBox.PasswordChanged += (_, _) => SaveSettings();
        streamerBotHostBox.TextChanged += (_, _) => SaveSettings();
        streamerBotPortBox.TextChanged += (_, _) => SaveSettings();
        streamerBotPasswordBox.PasswordChanged += (_, _) => SaveSettings();
        matchMessageBox.TextChanged += (_, _) => SaveSettings();
        streamMessageBox.TextChanged += (_, _) => SaveSettings();
        discordWebhookBox.PasswordChanged += (_, _) => SaveSettings();
    }
    private static TextBlock FieldLabel(string text) => new()
    {
        Text = text,
        Foreground = Brushes.Silver,
        FontSize = 10,
        FontWeight = FontWeights.Bold,
        VerticalAlignment = VerticalAlignment.Center,
        Margin = new Thickness(0, 0, 10, 0),
        Width = 155
    };

    private static void AddField(Grid grid, int column, string label, Control control)
    {
        var panel = new StackPanel { Margin = new Thickness(0, 0, 16, 0) };
        panel.Children.Add(new TextBlock { Text = label, Foreground = Brushes.Silver, FontSize = 10, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 0, 0, 4) });
        panel.Children.Add(control);
        Grid.SetColumn(panel, column);
        grid.Children.Add(panel);
    }

    private static void AddStatusIndicator(Panel parent, string label, Ellipse light)
    {
        var item = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 24, 0) };
        item.Children.Add(light);
        item.Children.Add(new TextBlock { Text = label, Foreground = Brushes.Silver, FontSize = 10, FontWeight = FontWeights.Bold, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(7, 0, 0, 0) });
        parent.Children.Add(item);
    }

    private void UpdateConnectionLights()
    {
        streamerBotLight.Fill = streamerBot?.IsConnected == true ? Brushes.LimeGreen : Brushes.Red;
        obsLight.Fill = obs?.IsConnected == true ? Brushes.LimeGreen : Brushes.Red;
        monitoringLight.Fill = monitorCts is not null && !monitorCts.IsCancellationRequested ? Brushes.LimeGreen : Brushes.Red;
    }

    private void LoadSavedSettings()
    {
        loadingSettings = true;
        var saved = EntitySettingsStore.Load();
        hostBox.Text = saved.ObsHost;
        portBox.Text = saved.ObsPort;
        passwordBox.Password = EntitySettingsStore.UnprotectPassword(saved.ObsPassword);
        streamerBotHostBox.Text = saved.StreamerBotHost;
        streamerBotPortBox.Text = saved.StreamerBotPort;
        streamerBotPasswordBox.Password = EntitySettingsStore.UnprotectPassword(saved.StreamerBotPassword);
        matchMessageBox.Text = string.IsNullOrWhiteSpace(saved.MatchMessage) ? EntitySettingsStore.DefaultMatchMessage : saved.MatchMessage;
        streamMessageBox.Text = string.IsNullOrWhiteSpace(saved.StreamMessage) ? EntitySettingsStore.DefaultStreamMessage : saved.StreamMessage;
        discordWebhookBox.Password = EntitySettingsStore.UnprotectPassword(saved.DiscordWebhookUrl);
    }

    private void SaveSettings()
    {
        if (loadingSettings) return;
        try
        {
            EntitySettingsStore.Save(new EntitySettings
            {
                ObsHost = hostBox.Text,
                ObsPort = portBox.Text,
                ObsPassword = EntitySettingsStore.ProtectPassword(passwordBox.Password),
                StreamerBotHost = streamerBotHostBox.Text,
                StreamerBotPort = streamerBotPortBox.Text,
                StreamerBotPassword = EntitySettingsStore.ProtectPassword(streamerBotPasswordBox.Password),
                MatchMessage = matchMessageBox.Text,
                StreamMessage = streamMessageBox.Text,
                DiscordWebhookUrl = EntitySettingsStore.ProtectPassword(discordWebhookBox.Password)
            });
        }
        catch (Exception ex)
        {
            detail.Text = "SETTINGS COULD NOT BE SAVED: " + ex.Message;
        }
    }

    private static string FormatChatMessage(string template, long bloodpoints, long total)
    {
        return template
            .Replace("{bloodpoints}", bloodpoints.ToString("N0"), StringComparison.OrdinalIgnoreCase)
            .Replace("{total_bloodpoints}", total.ToString("N0"), StringComparison.OrdinalIgnoreCase)
            .Replace("{player}", string.Empty, StringComparison.OrdinalIgnoreCase);
    }

    private async Task ConnectAsync()
    {
        connectButton.IsEnabled = false;
        captureButton.IsEnabled = false;
        status.Text = "CONNECTING...";
        status.Foreground = Brushes.Gold;
        try
        {
            if (!int.TryParse(portBox.Text.Trim(), out var port) || port is < 1 or > 65535)
                throw new InvalidOperationException("Enter a valid OBS WebSocket port.");
            obs?.Dispose();
            obs = new ObsClient();
            await obs.ConnectAsync(hostBox.Text.Trim(), port, passwordBox.Password);
            status.Text = "CONNECTED TO OBS";
            status.Foreground = Brushes.White;
            detail.Text = $"Connected successfully. Scene reference: {sceneBox.Text}. Capture source: {sourceBox.Text}.";
            captureButton.IsEnabled = true;
            autoMonitorButton.IsEnabled = true;
        }
        catch (Exception ex)
        {
            status.Text = "CONNECTION FAILED";
            status.Foreground = Brushes.OrangeRed;
            detail.Text = ex.Message;
            obs?.Dispose();
            obs = null;
            autoMonitorButton.IsEnabled = false;
        }
        finally { connectButton.IsEnabled = true; }
    }

    private async Task ConnectStreamerBotAsync()
    {
        connectStreamerBotButton.IsEnabled = false;
        try
        {
            if (!int.TryParse(streamerBotPortBox.Text.Trim(), out var port) || port is < 1 or > 65535)
                throw new InvalidOperationException("Enter a valid Streamer.bot WebSocket port.");
            streamerBot?.Dispose();
            streamerBot = new StreamerBotClient();
            await streamerBot.ConnectAsync(streamerBotHostBox.Text.Trim(), port, streamerBotPasswordBox.Password);
            streamerBotConnected = true;
            connectStreamerBotButton.Content = "CONNECT STREAMER.BOT";
            connectStreamerBotButton.Foreground = Brushes.White;
            UpdateConnectionLights();
            detail.Text = "Connected to Streamer.bot. Match announcements will be sent to Twitch chat when a confident result is detected.";
        }
        catch (Exception ex)
        {
            streamerBotConnected = false;
            streamerBot?.Dispose();
            streamerBot = null;
            connectStreamerBotButton.Content = "CONNECT STREAMER.BOT";
            connectStreamerBotButton.Foreground = Brushes.White;
            UpdateConnectionLights();
            detail.Text = "STREAMER.BOT CONNECTION FAILED: " + ex.Message;
        }
        finally { connectStreamerBotButton.IsEnabled = true; }
    }

    private void ResetStreamTotal()
    {
        // A reset must discard any partially accumulated OCR candidate so frames
        // observed before the reset cannot be accepted as a post-reset balance.
        candidateWalletBalance = null;
        candidateWalletIsResultsScreen = null;
        consecutiveWalletFrames = 0;
        int? currentWallet = analyzer?.ConfirmedWalletBalance;
        bloodpointSession.Reset(currentWallet);
        if (currentWallet.HasValue) analyzer?.CommitWalletBalance(currentWallet.Value);
        UpdateSessionTotal();
        UpdateBaselineText();
        RefreshMatchHistory();
        detail.Text = currentWallet.HasValue
            ? $"Stream total cleared. Current wallet ({currentWallet.Value:N0} BP) is now the new baseline."
            : "Stream total cleared. The next confirmed wallet scan will establish the new baseline.";
    }

    private void UpdateSessionTotal() =>
        sessionTotalText.Text = $"STREAM BLOODPOINTS: {bloodpointSession.Total:N0}";

    private void UpdateBaselineText()
    {
        if (analyzer?.ConfirmedWalletBalance is int balance)
        {
            baselineText.Text = $"WALLET BASELINE: {balance:N0} BP";
            baselineText.Foreground = Brushes.LightGreen;
        }
        else
        {
            baselineText.Text = "WALLET BASELINE: NOT SET";
            baselineText.Foreground = Brushes.Gold;
        }
    }

    private async Task ApplyManualAdjustmentAsync(bool add)
    {
        if (!int.TryParse(manualAdjustmentBox.Text.Trim(), out var amount) || amount <= 0)
        {
            detail.Text = "Enter a valid positive whole-number Bloodpoints amount.";
            return;
        }

        var adjustment = add ? amount : -amount;
        await announceGate.WaitAsync();
        try
        {
            if (!bloodpointSession.TryApplyAdjustment(adjustment, out var total))
            {
                detail.Text = add
                    ? "The adjustment could not be applied. Check that the amount is valid."
                    : "Cannot remove more Bloodpoints than the current stream total.";
                return;
            }

            UpdateSessionTotal();
            RefreshMatchHistory();
            var signedAmount = adjustment > 0 ? $"+{adjustment:N0}" : $"-{Math.Abs((long)adjustment):N0}";
            if (!streamerBotConnected || streamerBot?.IsConnected != true)
            {
                detail.Text = $"MANUAL ADJUSTMENT APPLIED ({signedAmount} BP). Stream total: {total:N0}. Streamer.bot is not connected, so chat was not notified.";
                return;
            }

            try
            {
                await streamerBot.SendTwitchMessageAsync($"Manual Bloodpoints adjustment: {signedAmount} BP | Stream total: {total:N0}");
                detail.Text = $"MANUAL ADJUSTMENT APPLIED AND ANNOUNCED ({signedAmount} BP). Stream total: {total:N0}.";
            }
            catch (Exception ex)
            {
                detail.Text = $"MANUAL ADJUSTMENT APPLIED ({signedAmount} BP), BUT CHAT ANNOUNCEMENT FAILED: {ex.Message}";
            }
        }
        catch (Exception ex)
        {
            detail.Text = "MANUAL ADJUSTMENT FAILED: " + ex.Message;
        }
        finally { announceGate.Release(); }
    }

    private void RefreshMatchHistory()
    {
        matchHistoryList.Items.Clear();
        foreach (var match in bloodpointSession.History.Take(12))
        {
            var time = match.RecordedAt.ToLocalTime().ToString("MMM d, h:mm tt");
            var signedAmount = match.Bloodpoints >= 0 ? $"+{match.Bloodpoints:N0}" : $"-{Math.Abs((long)match.Bloodpoints):N0}";
            matchHistoryList.Items.Add($"{time}  |  {signedAmount} BP  |  {match.StreamTotal:N0} total");
        }

        if (matchHistoryList.Items.Count == 0)
            matchHistoryList.Items.Add("No matches recorded yet.");
    }
    private async Task AnnounceWalletGainAsync(int gained)
    {
        await announceGate.WaitAsync();
        try
        {
            var total = bloodpointSession.Total;
            UpdateSessionTotal();
            RefreshMatchHistory();
            if (!streamerBotConnected || streamerBot?.IsConnected != true)
            {
                detail.Text = $"WALLET GAIN RECORDED. Added {gained:N0} Bloodpoints. Stream total: {total:N0}. Streamer.bot is not connected, so chat was not notified.";
                return;
            }
            var message = FormatChatMessage(matchMessageBox.Text, gained, total);
            try
            {
                await streamerBot.SendTwitchMessageAsync(message);
                detail.Text = $"WALLET GAIN RECORDED AND ANNOUNCED. Added {gained:N0} Bloodpoints. Stream total: {total:N0}.";
            }
            catch (Exception ex) { detail.Text = $"WALLET GAIN RECORDED, BUT CHAT ANNOUNCEMENT FAILED: {ex.Message}"; }
        }
        catch (Exception ex) { detail.Text = "WALLET GAIN RECORDING FAILED: " + ex.Message; }
        finally { announceGate.Release(); }
    }

    private async Task TestDiscordWebhookAsync()
    {
        var webhookUrl = discordWebhookBox.Password.Trim();
        if (string.IsNullOrWhiteSpace(webhookUrl))
        {
            detail.Text = "Enter a Discord webhook URL before testing it.";
            return;
        }

        testDiscordWebhookButton.IsEnabled = false;
        try
        {
            await DiscordWebhookClient.SendAsync(webhookUrl, "The Entity Discord webhook is connected. Final stream Bloodpoints totals will be posted here when monitoring stops.");
            detail.Text = "DISCORD WEBHOOK TEST SUCCEEDED. A test message was posted in your Discord channel.";
        }
        catch (Exception ex)
        {
            detail.Text = "DISCORD WEBHOOK TEST FAILED: " + ex.Message;
        }
        finally
        {
            testDiscordWebhookButton.IsEnabled = true;
        }
    }

    private async Task AnnounceStreamTotalAsync()
    {
        await announceGate.WaitAsync();
        try
        {
            var total = bloodpointSession.Total;
            var twitchSent = false;
            var discordSent = false;
            var failures = new List<string>();

            if (streamerBotConnected && streamerBot?.IsConnected == true)
            {
                try
                {
                    var twitchMessage = FormatChatMessage(streamMessageBox.Text, total, total);
                    await streamerBot.SendTwitchMessageAsync(twitchMessage);
                    twitchSent = true;
                }
                catch (Exception ex)
                {
                    failures.Add("Twitch: " + ex.Message);
                }
            }
            else
            {
                failures.Add("Twitch was not sent because Streamer.bot is not connected.");
            }

            var webhookUrl = discordWebhookBox.Password.Trim();
            if (!string.IsNullOrWhiteSpace(webhookUrl))
            {
                try
                {
                    var discordMessage = $"🩸 **The Entity — Stream Summary**\nTotal Bloodpoints earned this stream: **{total:N0}**";
                    await DiscordWebhookClient.SendAsync(webhookUrl, discordMessage);
                    discordSent = true;
                }
                catch (Exception ex)
                {
                    failures.Add("Discord: " + ex.Message);
                }
            }

            var sentTo = new List<string>();
            if (twitchSent) sentTo.Add("Twitch");
            if (discordSent) sentTo.Add("Discord");
            var sentText = sentTo.Count > 0 ? "Final total sent to " + string.Join(" and ", sentTo) + "." : "Final total was not sent to any chat destination.";
            detail.Text = $"AUTOMATIC MONITORING STOPPED. Final stream total: {total:N0} Bloodpoints. {sentText}" + (failures.Count > 0 ? " " + string.Join(" ", failures) : "");
        }
        finally
        {
            announceGate.Release();
        }
    }

    private async Task CaptureAsync()
    {
        if (obs is null) return;
        captureButton.IsEnabled = false;
        status.Text = "REQUESTING OBS SCREENSHOT...";
        status.Foreground = Brushes.Gold;
        try
        {
            await CaptureFrameAsync(announceImmediately: false, updateDetectionState: false);
        }
        catch (Exception ex)
        {
            status.Text = "SCREENSHOT FAILED";
            status.Foreground = Brushes.OrangeRed;
            detail.Text = ex.Message;
        }
        finally { captureButton.IsEnabled = obs is not null; }
    }

    private async Task CaptureFrameAsync(bool announceImmediately, bool updateDetectionState = true)
    {
        if (obs is null) return;
        var dataUri = await obs.GetScreenshotAsync(sourceBox.Text.Trim());
        var comma = dataUri.IndexOf(',');
        var base64 = comma >= 0 ? dataUri[(comma + 1)..] : dataUri;
        var bytes = Convert.FromBase64String(base64);
        lastScreenshotBytes = bytes;

        using var stream = new MemoryStream(bytes);
        var bitmap = new BitmapImage();
        bitmap.BeginInit();
        bitmap.CacheOption = BitmapCacheOption.OnLoad;
        bitmap.StreamSource = stream;
        bitmap.EndInit();
        bitmap.Freeze();
        preview.Source = bitmap;

        var result = AnalyzeCurrentFrame(announceImmediately);
        if (updateDetectionState)
            UpdateAutomaticDetectionState(result);
    }
    private DbdAnalysis? AnalyzeCurrentFrame(bool announce = true)
    {
        if (lastScreenshotBytes is null) return null;
        if (analyzer is null)
        {
            status.Text = "OCR NOT READY";
            status.Foreground = Brushes.OrangeRed;
            var diagnostic = ocrInitializationError ?? "No exception was recorded during OCR startup.";
            detail.Text = "OCR INITIALIZATION ERROR: " + diagnostic;
            resultText.Text = "OCR FAILED: " + (ocrInitializationError ?? "Unknown initialization error");
            return null;
        }

        try
        {
            var result = analyzer.Analyze(lastScreenshotBytes);
            if (!result.PlayerFound)
            {
                status.Text = "WALLET COUNTER NOT VISIBLE";
                status.Foreground = Brushes.Orange;
            }
            else if (analyzer.ConfirmedWalletBalance.HasValue)
            {
                var modeLabel = result.IsResultsScreen ? "RESULTS SCREEN" : "LOBBY";
                status.Text = $"[{modeLabel}] WALLET ({analyzer.ConfirmedWalletBalance.Value:N0} BP)";
                status.Foreground = Brushes.LightGreen;
            }
            else
            {
                var bp = result.Bloodpoints?.ToString("N0") ?? "NOT READ";
                status.Text = $"WALLET DETECTED ({bp} BP) — LOCKING BASELINE";
                status.Foreground = Brushes.Gold;
            }
            detail.Text = result.Detail;
            return result;
        }
        catch (Exception ex)
        {
            status.Text = "ANALYSIS FAILED";
            status.Foreground = Brushes.OrangeRed;
            detail.Text = ex.Message;
            return null;
        }
    }

    private void UpdateAutomaticDetectionState(DbdAnalysis? result)
    {
        if (result is null || analyzer is null || !result.PlayerFound || !result.Bloodpoints.HasValue)
        {
            candidateWalletBalance = null;
            candidateWalletIsResultsScreen = null;
            consecutiveWalletFrames = 0;
            return;
        }

        int currentWallet = result.Bloodpoints.Value;
        bool isResultsScreen = result.IsResultsScreen;
        if (candidateWalletBalance == currentWallet && candidateWalletIsResultsScreen == isResultsScreen)
            consecutiveWalletFrames++;
        else
        {
            candidateWalletBalance = currentWallet;
            candidateWalletIsResultsScreen = isResultsScreen;
            consecutiveWalletFrames = 1;
        }

        if (consecutiveWalletFrames < 3) return;

        int? previousWallet = bloodpointSession.LastConfirmedWalletBalance;

        var decision = WalletGainPolicy.Evaluate(previousWallet, currentWallet, isResultsScreen);
        if (decision == WalletReadingDecision.EstablishBaseline &&
            (!previousWallet.HasValue || previousWallet.Value <= 0))
        {
            bloodpointSession.EstablishWalletBaseline(currentWallet);
            analyzer?.CommitWalletBalance(currentWallet);
            status.Text = "WALLET BASELINE ESTABLISHED";
            status.Foreground = Brushes.LightGreen;
            detail.Text = $"Wallet baseline set to {currentWallet:N0} BP. No earnings were added or announced.";
            return;
        }

        if (decision == WalletReadingDecision.HoldForTrustedLobbyBaseline)
        {
            status.Text = "WALLET BASELINE NOT TRUSTED — WAITING FOR LOBBY";
            status.Foreground = Brushes.Gold;
            detail.Text = "No trusted wallet baseline is available. This reading has not been accepted as earnings or announced. A stable, positive lobby/menu reading is required to establish the baseline.";
            return;
        }

        if (decision == WalletReadingDecision.HoldForResultsScreen)
        {
            status.Text = "WALLET INCREASE HELD — WAITING FOR RESULTS SCREEN";
            status.Foreground = Brushes.Gold;
            detail.Text = $"A stable wallet increase from {previousWallet!.Value:N0} to {currentWallet:N0} BP was seen outside the DBD results screen. It has not been added or announced. The previous baseline is being retained until the results screen confirms the increase.";
            return;
        }

        if (decision == WalletReadingDecision.IgnoreInvalid)
        {
            status.Text = "WALLET READING REJECTED";
            status.Foreground = Brushes.Gold;
            detail.Text = "The OCR wallet reading was outside the accepted range and was ignored.";
            return;
        }

        int gained = bloodpointSession.ProcessWalletBalance(currentWallet, out var total);
        analyzer.CommitWalletBalance(currentWallet);
        UpdateBaselineText();

        if (gained > 0)
        {
            resultText.Text = $"BLOODPOINTS GAINED: +{gained:N0}";
            status.Text = $"WALLET GAIN CONFIRMED (+{gained:N0} BP)";
            status.Foreground = Brushes.LightGreen;
            _ = AnnounceWalletGainAsync(gained);
        }
        else if (!previousWallet.HasValue)
        {
            status.Text = $"WALLET BASELINE ESTABLISHED ({currentWallet:N0} BP)";
            status.Foreground = Brushes.LightGreen;
            detail.Text = $"Starting wallet balance saved at {currentWallet:N0} BP. Future increases count toward this stream.";
        }
        else if (currentWallet < previousWallet.Value)
        {
            status.Text = $"WALLET SPENDING DETECTED ({currentWallet:N0} BP)";
            status.Foreground = Brushes.Gold;
            detail.Text = $"Wallet decreased from {previousWallet.Value:N0} to {currentWallet:N0} BP. Stream earnings remain {total:N0}; spending was not subtracted.";
        }
        else
        {
            status.Text = $"WALLET VERIFIED ({currentWallet:N0} BP)";
            status.Foreground = Brushes.LightGreen;
        }
    }

    private async Task ToggleAutoMonitoringAsync()
    {
        if (monitorCts is not null)
        {
            var stoppingTask = monitorTask;
            autoMonitorButton.IsEnabled = false;
            monitorCts.Cancel();
            if (stoppingTask is not null)
                await stoppingTask;

            monitorTask = null;
            autoMonitorButton.Content = "START AUTO MONITORING";
            autoMonitorButton.Foreground = Brushes.White;

            await AnnounceStreamTotalAsync();
            autoMonitorButton.IsEnabled = obs is not null;
            return;
        }

        if (obs is null)
        {
            detail.Text = "Connect to OBS before starting automatic monitoring.";
            return;
        }

        monitorCts = new CancellationTokenSource();
        consecutiveWalletFrames = 0;
        candidateWalletBalance = null;
        candidateWalletIsResultsScreen = null;
        autoMonitorButton.Content = "STOP AUTO MONITORING";
        autoMonitorButton.Foreground = Brushes.LightGreen;
        status.Text = "AUTO MONITORING — READING WALLET BASELINE";
        status.Foreground = Brushes.LightGreen;
        detail.Text = "Verifying the wallet. Every confirmed increase is added to this stream; spending never reduces earnings.";
        monitorTask = MonitorLoopAsync(monitorCts.Token);
        await monitorTask;
    }

    private async Task MonitorLoopAsync(CancellationToken cancellationToken)
    {
        try
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                try
                {
                    if (obs?.IsConnected != true)
                    {
                        status.Text = "RECONNECTING TO OBS...";
                        status.Foreground = Brushes.Gold;
                        if (!await TryReconnectObsAsync(cancellationToken))
                        {
                            await Task.Delay(TimeSpan.FromSeconds(5), cancellationToken);
                            continue;
                        }
                    }

                    await CaptureFrameAsync(announceImmediately: false);
                    await Task.Delay(TimeSpan.FromMilliseconds(750), cancellationToken);
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    // A transient screenshot/WebSocket failure must not kill monitoring.
                    status.Text = "OBS CAPTURE INTERRUPTED — RETRYING";
                    status.Foreground = Brushes.Gold;
                    detail.Text = "A temporary OBS capture error occurred: " + ex.Message +
                        " Monitoring is still active and will reconnect automatically.";

                    obs?.Dispose();
                    obs = null;

                    await Task.Delay(TimeSpan.FromSeconds(2), cancellationToken);
                    await TryReconnectObsAsync(cancellationToken);
                    await Task.Delay(TimeSpan.FromSeconds(1), cancellationToken);
                }
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Normal stop.
        }
        finally
        {
            if (monitorCts?.Token == cancellationToken)
            {
                monitorCts.Dispose();
                monitorCts = null;
                autoMonitorButton.Content = "START AUTO MONITORING";
                autoMonitorButton.Foreground = Brushes.White;
            }
        }
    }

    private async Task<bool> TryReconnectObsAsync(CancellationToken cancellationToken)
    {
        if (cancellationToken.IsCancellationRequested)
            return false;

        try
        {
            if (!int.TryParse(portBox.Text.Trim(), out var port) || port is < 1 or > 65535)
                throw new InvalidOperationException("The OBS WebSocket port is invalid.");

            obs?.Dispose();
            obs = new ObsClient();
            await obs.ConnectAsync(hostBox.Text.Trim(), port, passwordBox.Password);

            if (cancellationToken.IsCancellationRequested)
            {
                obs.Dispose();
                obs = null;
                return false;
            }

            captureButton.IsEnabled = true;
            autoMonitorButton.IsEnabled = true;
            status.Text = "RECONNECTED TO OBS — MONITORING RESUMED";
            status.Foreground = Brushes.LightGreen;
            detail.Text = "OBS connection restored. Automatic wallet monitoring has resumed.";
            return true;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return false;
        }
        catch (Exception ex)
        {
            obs?.Dispose();
            obs = null;
            status.Text = "OBS RECONNECT FAILED — WILL RETRY";
            status.Foreground = Brushes.Gold;
            detail.Text = "Could not reconnect to OBS: " + ex.Message +
                " Automatic monitoring remains active and will try again.";
            return false;
        }
    }

    protected override void OnClosed(EventArgs e)
    {
        SaveSettings();
        connectionStatusTimer.Stop();
        monitorCts?.Cancel();
        monitorCts?.Dispose();
        obs?.Dispose();
        streamerBot?.Dispose();
        analyzer?.Dispose();
        base.OnClosed(e);
    }
}
public sealed class ObsClient : IDisposable
{
    private readonly ClientWebSocket socket = new();
    private readonly SemaphoreSlim gate = new(1, 1);
    private int requestNumber;

    public bool IsConnected => socket.State == WebSocketState.Open;

    public async Task ConnectAsync(string host, int port, string password)
    {
        await socket.ConnectAsync(new Uri($"ws://{host}:{port}"), CancellationToken.None);
        using var hello = await ReceiveJsonAsync();
        if (hello.RootElement.GetProperty("op").GetInt32() != 0)
            throw new InvalidOperationException("OBS did not send a WebSocket Hello message.");

        var helloData = hello.RootElement.GetProperty("d");
        var identifyData = new Dictionary<string, object?> { ["rpcVersion"] = 1 };
        if (helloData.TryGetProperty("authentication", out var auth))
        {
            if (string.IsNullOrEmpty(password))
                throw new InvalidOperationException("OBS requires a WebSocket password. Enter it and reconnect.");
            var salt = auth.GetProperty("salt").GetString()!;
            var challenge = auth.GetProperty("challenge").GetString()!;
            var secret = Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(password + salt)));
            var authentication = Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(secret + challenge)));
            identifyData["authentication"] = authentication;
        }

        await SendJsonAsync(new { op = 1, d = identifyData });
        using var identified = await ReceiveJsonAsync();
        if (identified.RootElement.GetProperty("op").GetInt32() != 2)
            throw new InvalidOperationException("OBS did not confirm the WebSocket connection.");
    }

    public async Task<string> GetScreenshotAsync(string sourceName)
    {
        var reply = await RequestAsync("GetSourceScreenshot", new
        {
            sourceName,
            imageFormat = "png",
            imageCompressionQuality = -1
        });
        return reply.GetProperty("imageData").GetString() ?? throw new InvalidOperationException("OBS returned an empty screenshot.");
    }

    private async Task<JsonElement> RequestAsync(string type, object data)
    {
        await gate.WaitAsync();
        try
        {
            var id = Interlocked.Increment(ref requestNumber).ToString();
            await SendJsonAsync(new { op = 6, d = new { requestType = type, requestId = id, requestData = data } });
            while (true)
            {
                using var response = await ReceiveJsonAsync();
                var root = response.RootElement;
                if (root.GetProperty("op").GetInt32() != 7) continue;
                var d = root.GetProperty("d");
                if (d.GetProperty("requestId").GetString() != id) continue;
                var requestStatus = d.GetProperty("requestStatus");
                if (!requestStatus.GetProperty("result").GetBoolean())
                    throw new InvalidOperationException(requestStatus.TryGetProperty("comment", out var comment) ? comment.GetString() ?? "OBS request failed." : "OBS request failed.");
                return d.GetProperty("responseData").Clone();
            }
        }
        finally { gate.Release(); }
    }

    private async Task SendJsonAsync(object value)
    {
        var bytes = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(value));
        await socket.SendAsync(bytes.AsMemory(), WebSocketMessageType.Text, true, CancellationToken.None);
    }

    private async Task<JsonDocument> ReceiveJsonAsync()
    {
        using var buffer = new MemoryStream();
        var chunk = new byte[8192];
        ValueWebSocketReceiveResult result;
        do
        {
            result = await socket.ReceiveAsync(chunk.AsMemory(), CancellationToken.None);
            if (result.MessageType == WebSocketMessageType.Close)
                throw new InvalidOperationException("OBS closed the WebSocket connection.");
            buffer.Write(chunk, 0, result.Count);
        } while (!result.EndOfMessage);
        return JsonDocument.Parse(buffer.ToArray());
    }

    public void Dispose()
    {
        socket.Dispose();
        gate.Dispose();
    }
}

public sealed class EntitySettings
{
    public string ObsHost { get; set; } = "127.0.0.1";
    public string ObsPort { get; set; } = "4455";
    public string ObsPassword { get; set; } = "";
    public string StreamerBotHost { get; set; } = "127.0.0.1";
    public string StreamerBotPort { get; set; } = "8080";
    public string StreamerBotPassword { get; set; } = "";
    public string MatchMessage { get; set; } = EntitySettingsStore.DefaultMatchMessage;
    public string StreamMessage { get; set; } = EntitySettingsStore.DefaultStreamMessage;
    public string DiscordWebhookUrl { get; set; } = "";
}

public static class EntitySettingsStore
{
    public const string DefaultMatchMessage = "🩸 {bloodpoints} Bloodpoints this match | Stream total: {total_bloodpoints}";
    public const string DefaultStreamMessage = "🩸 Stream complete! You earned {total_bloodpoints} Bloodpoints this stream!";

    private static readonly string FilePath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "TheEntity", "settings.json");

    public static EntitySettings Load()
    {
        try
        {
            if (!File.Exists(FilePath)) return new EntitySettings();
            return JsonSerializer.Deserialize<EntitySettings>(File.ReadAllText(FilePath)) ?? new EntitySettings();
        }
        catch
        {
            return new EntitySettings();
        }
    }

    public static void Save(EntitySettings settings)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        var temporaryPath = FilePath + ".tmp";
        File.WriteAllText(temporaryPath, JsonSerializer.Serialize(settings, new JsonSerializerOptions { WriteIndented = true }));
        File.Move(temporaryPath, FilePath, true);
    }

    public static string ProtectPassword(string password)
    {
        if (string.IsNullOrEmpty(password)) return "";
        var input = CreateBlob(Encoding.UTF8.GetBytes(password));
        try
        {
            if (!CryptProtectData(ref input, null, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, 0, out var output))
                throw new Win32Exception(Marshal.GetLastWin32Error());
            try
            {
                var encrypted = new byte[output.cbData];
                Marshal.Copy(output.pbData, encrypted, 0, output.cbData);
                return Convert.ToBase64String(encrypted);
            }
            finally { if (output.pbData != IntPtr.Zero) LocalFree(output.pbData); }
        }
        finally { if (input.pbData != IntPtr.Zero) Marshal.FreeHGlobal(input.pbData); }
    }

    public static string UnprotectPassword(string encryptedPassword)
    {
        if (string.IsNullOrEmpty(encryptedPassword)) return "";
        DataBlob input = default;
        try
        {
            input = CreateBlob(Convert.FromBase64String(encryptedPassword));
            if (!CryptUnprotectData(ref input, out var description, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, 0, out var output))
                return "";
            if (description != IntPtr.Zero) LocalFree(description);
            try
            {
                var decrypted = new byte[output.cbData];
                Marshal.Copy(output.pbData, decrypted, 0, output.cbData);
                return Encoding.UTF8.GetString(decrypted);
            }
            finally { if (output.pbData != IntPtr.Zero) LocalFree(output.pbData); }
        }
        catch
        {
            return "";
        }
        finally { if (input.pbData != IntPtr.Zero) Marshal.FreeHGlobal(input.pbData); }
    }

    private static DataBlob CreateBlob(byte[] bytes)
    {
        var pointer = Marshal.AllocHGlobal(bytes.Length);
        Marshal.Copy(bytes, 0, pointer, bytes.Length);
        return new DataBlob { cbData = bytes.Length, pbData = pointer };
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct DataBlob
    {
        public int cbData;
        public IntPtr pbData;
    }

    [DllImport("crypt32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CryptProtectData(ref DataBlob dataIn, string? dataDescription, IntPtr optionalEntropy, IntPtr reserved, IntPtr promptStruct, uint flags, out DataBlob dataOut);

    [DllImport("crypt32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CryptUnprotectData(ref DataBlob dataIn, out IntPtr dataDescription, IntPtr optionalEntropy, IntPtr reserved, IntPtr promptStruct, uint flags, out DataBlob dataOut);

    [DllImport("kernel32.dll")]
    private static extern IntPtr LocalFree(IntPtr memory);
}
