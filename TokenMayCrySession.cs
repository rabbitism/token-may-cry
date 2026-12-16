using System.Reflection;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Everywhere.Chat;
using Everywhere.Configuration;
using Everywhere.I18N;
using Everywhere.Modding.Abstractions;

namespace Rabbitism.TokenMayCry;

/// <summary>
/// Owns the polling loop, the optional ForegroundOperationCompleted hook, local records
/// and the in-chat reveal control. The reveal is injected directly into the ChatWindow
/// content root Panel, so it lives inside the chat window instead of a separate window.
/// </summary>
internal sealed class TokenMayCrySession : IAsyncDisposable
{
    private const string ChatWindowTypeName = "Everywhere.Views.ChatWindow";
    private const string DemoFlagFileName = "demo.flag";
    private const double RevealRightMarginDips = 14;
    private const double RevealBottomMarginDips = 128;
    private const double DemoGapSeconds = 1.2;

    // Internal host event that fires exactly when a foreground chat operation finishes.
    // It is optional: if a future host removes it, polling IsBusy still drives scoring.
    private static readonly EventInfo? ForegroundCompletedEvent =
        typeof(ChatContext).GetEvent("ForegroundOperationCompleted", BindingFlags.Instance | BindingFlags.NonPublic);

    private readonly IModContext _context;
    private readonly IChatContextManager? _chatManager;
    private readonly bool _demoMode;
    private readonly Dictionary<Guid, Guid> _scoredRounds = new();
    private readonly TokenMayCryRecord _record;
    private readonly TokenMayCrySettings _settings;
    private readonly List<WeakReference<SettingsSelectionItem>> _styleItems = [];

    private DispatcherTimer? _tickTimer;
    private IDisposable? _pendingEvaluation;
    private IAsyncDisposable? _settingsRegistration;

    private ChatContext? _currentContext;
    private ChatContext? _hookedContext;
    private Delegate? _foregroundHandler;
    private bool _wasBusy;

    private Window? _attachedWindow;
    private Panel? _attachedPanel;
    private Grid? _wrapper;
    private Control? _wrappedContent;
    private RankRevealControl? _reveal;
    private Window? _demoHost;

    private bool _started;
    private bool _disposed;
    private int _demoIndex;
    private DateTime _lastDemoUtc = DateTime.MinValue;

    public TokenMayCrySession(IModContext context)
    {
        _context = context;
        _chatManager = context.Services.GetService(typeof(IChatContextManager)) as IChatContextManager;
        _record = TokenMayCryRecordStore.Load(context.DataDirectory);
        _settings = TokenMayCrySettingsStore.Load(context.DataDirectory);
        _demoMode = DetectDemoMode(context.DataDirectory);
    }

    private static bool DetectDemoMode(string dataDirectory)
    {
        try
        {
            if (string.Equals(Environment.GetEnvironmentVariable("TOKEN_MAY_CRY_DEMO"), "1", StringComparison.Ordinal))
            {
                return true;
            }

            if (File.Exists(Path.Combine(dataDirectory, DemoFlagFileName)))
            {
                return true;
            }

            foreach (var arg in Environment.GetCommandLineArgs())
            {
                if (string.Equals(arg, "--dev-host", StringComparison.OrdinalIgnoreCase)) return true;
            }
        }
        catch
        {
            // Ignore environment lookup failures and behave like a normal install.
        }

        return false;
    }

    public async ValueTask StartAsync(CancellationToken cancellationToken)
    {
        if (_started) return;
        _started = true;
        if (_context.StopReason == ModStopReason.Exit) return;

        await Dispatcher.UIThread.InvokeAsync(() =>
        {
            if (_disposed) return;
            RegisterSettings();
            _tickTimer = new DispatcherTimer(TimeSpan.FromMilliseconds(80), DispatcherPriority.Background, (_, _) => OnTick());
            _tickTimer.Start();
            OnTick();
        });
    }

    private void OnTick()
    {
        if (_disposed) return;
        PollStyleSetting();

        try
        {
            if (_demoMode)
            {
                TickDemo();
            }
            else
            {
                TickChat();
            }
        }
        catch
        {
            // Scoring must never take the chat UI down with it.
        }

        UpdateRevealState();
    }

    // ------------------------------------------------------------- real chats

    private void TickChat()
    {
        var manager = _chatManager;
        if (manager is null) return;

        ChatContext? current;
        try
        {
            current = manager.Current;
        }
        catch
        {
            return;
        }

        if (!ReferenceEquals(current, _currentContext))
        {
            UnhookContext();
            _pendingEvaluation?.Dispose();
            _pendingEvaluation = null;
            _currentContext = current;
            _wasBusy = false;

            if (current is not null)
            {
                HookContext(current);
                _wasBusy = SafeIsBusy(current);

                // Baseline an idle chat so enabling the mod (or switching chats / branches)
                // never replays an old round. A busy chat is deliberately not baselined:
                // its in-flight round is scored when it finishes.
                if (!_wasBusy)
                {
                    try
                    {
                        var chatId = current.Data.Metadata.Id;
                        if (RoundMetricsExtractor.TryGetLastAssistantId(current) is { } lastId && !_scoredRounds.ContainsKey(chatId))
                        {
                            _scoredRounds[chatId] = lastId;
                        }
                    }
                    catch
                    {
                        // Ignore transient graph state.
                    }
                }
            }
        }

        if (current is null) return;

        var nowBusy = SafeIsBusy(current);
        if (_wasBusy && !nowBusy)
        {
            EvaluateRound(current, "busy-fell");
        }
        _wasBusy = nowBusy;

        // Fallback for hosts where the foreground-completed hook is unavailable and for
        // rounds whose foreground completed while a background job kept IsBusy true.
        if (!nowBusy && RoundMetricsExtractor.TryGetTrailingAssistant(current, out var nodeId, out var finishedAt))
        {
            Guid chatId;
            try
            {
                chatId = current.Data.Metadata.Id;
            }
            catch
            {
                return;
            }

            var age = (DateTimeOffset.UtcNow - finishedAt).TotalSeconds;
            if (!IsScored(chatId, nodeId) && age >= -2.0 && age <= 4.0)
            {
                EvaluateRound(current, "poll");
            }
        }
    }

    private static bool SafeIsBusy(ChatContext context)
    {
        try
        {
            return context.IsBusy;
        }
        catch
        {
            return false;
        }
    }

    private void EvaluateRound(ChatContext context, string reason)
    {
        _ = reason;
        if (_disposed) return;
        if (!ReferenceEquals(context, _currentContext)) return;

        var metrics = RoundMetricsExtractor.TryExtract(context);
        if (metrics is null) return;

        if (IsScored(metrics.ChatId, metrics.AssistantNodeId)) return;
        RememberScored(metrics.ChatId, metrics.AssistantNodeId);

        var result = StyleScore.Compute(metrics);
        var presentation = BuildRealPresentation(result, metrics);
        PlayPresentation(presentation);
    }

    private ScorePresentation BuildRealPresentation(StyleScoreResult result, RoundMetrics metrics)
    {
        var now = DateTimeOffset.Now;
        var isNewRecord = result.Score > _record.BestScore && result.Score > 0;
        if (isNewRecord)
        {
            _record.BestScore = result.Score;
            _record.BestRank = StyleRanks.Key(result.Rank);
        }

        _record.TotalRounds++;
        _record.Streak = result.Rank >= StyleRank.S ? _record.Streak + 1 : 0;
        _record.RecentRanks.Add(StyleRanks.Key(result.Rank));
        if (_record.RecentRanks.Count > 8)
        {
            _record.RecentRanks.RemoveRange(0, _record.RecentRanks.Count - 8);
        }

        TokenMayCryRecordStore.Save(_context.DataDirectory, _record);

        var history = new List<StyleRank>(6);
        var start = Math.Max(0, _record.RecentRanks.Count - 6);
        for (var i = start; i < _record.RecentRanks.Count; i++)
        {
            if (Enum.TryParse<StyleRank>(_record.RecentRanks[i], ignoreCase: true, out var rank))
            {
                history.Add(rank);
            }
        }
        if (history.Count > 6) history.RemoveRange(0, history.Count - 6);

        return new ScorePresentation
        {
            Result = result,
            MissionText = $"MISSION #{_record.TotalRounds:000}  //  {now:yyyy-MM-dd HH:mm}",
            Timestamp = now,
            History = history,
            IsNewRecord = isNewRecord,
            BestScore = _record.BestScore,
            Streak = _record.Streak,
            GenerationSeconds = metrics.GenerationSeconds,
            AssistantMessageCount = metrics.AssistantMessageCount,
            ToolCallCount = metrics.ToolCallCount,
            InputTokens = metrics.InputTokens,
            OutputTokens = metrics.OutputTokens
        };
    }

    private bool IsScored(Guid chatId, Guid assistantNodeId) =>
        _scoredRounds.TryGetValue(chatId, out var scoredId) && scoredId == assistantNodeId;

    private void RememberScored(Guid chatId, Guid assistantNodeId)
    {
        _scoredRounds[chatId] = assistantNodeId;
        if (_scoredRounds.Count > 512) _scoredRounds.Clear();
        _scoredRounds[chatId] = assistantNodeId;
    }

    // ---------------------------------------------------- foreground-completed hook

    private void HookContext(ChatContext context)
    {
        if (ForegroundCompletedEvent is null) return;
        try
        {
            Action<ChatContext> handler = OnForegroundCompleted;
            ForegroundCompletedEvent.AddEventHandler(context, handler);
            _hookedContext = context;
            _foregroundHandler = handler;
        }
        catch
        {
            _hookedContext = null;
            _foregroundHandler = null;
        }
    }

    private void UnhookContext()
    {
        try
        {
            if (_hookedContext is not null && _foregroundHandler is not null)
            {
                ForegroundCompletedEvent?.RemoveEventHandler(_hookedContext, _foregroundHandler);
            }
        }
        catch
        {
            // The context may already be torn down.
        }

        _hookedContext = null;
        _foregroundHandler = null;
    }

    private void OnForegroundCompleted(ChatContext context)
    {
        if (_disposed) return;
        try
        {
            Dispatcher.UIThread.Post(() => ScheduleEvaluationOnUi(context), DispatcherPriority.Background);
        }
        catch
        {
            // Dispatcher is shutting down.
        }
    }

    private void ScheduleEvaluationOnUi(ChatContext context)
    {
        if (_disposed) return;
        _pendingEvaluation?.Dispose();
        _pendingEvaluation = DispatcherTimer.RunOnce(() =>
        {
            _pendingEvaluation = null;
            if (_disposed) return;
            if (!ReferenceEquals(context, _currentContext)) return;
            if (_chatManager is not null && !ReferenceEquals(_chatManager.Current, context)) return;
            EvaluateRound(context, "event");
        }, TimeSpan.FromMilliseconds(160), DispatcherPriority.Background);
    }

    // ----------------------------------------------------------- demo carousel

    private void TickDemo()
    {
        if (_reveal is not null && _reveal.IsPlaying) return;
        var now = DateTime.UtcNow;
        if ((now - _lastDemoUtc).TotalSeconds < DemoGapSeconds) return;

        _lastDemoUtc = now;
        // Start the carousel at S so the first impression is a high-grade reveal:
        // S -> SS -> SSS -> D -> C -> B -> A.
        var index = (4 + _demoIndex) % DemoRounds.ExpectedRanks.Length;
        _demoIndex = (_demoIndex + 1) % DemoRounds.ExpectedRanks.Length;

        var metrics = DemoRounds.Create(index);
        var result = StyleScore.Compute(metrics);
        PlayPresentation(BuildDemoPresentation(result, metrics, index));
    }

    private ScorePresentation BuildDemoPresentation(StyleScoreResult result, RoundMetrics metrics, int index)
    {
        var history = new List<StyleRank>(4);
        for (var offset = -3; offset <= 0; offset++)
        {
            var i = (index + offset + 7 * 4) % 7;
            history.Add(DemoRounds.ExpectedRanks[i]);
        }

        var isNewRecord = result.Rank >= StyleRank.SS;
        var streak = result.Rank switch
        {
            StyleRank.SSS => 3,
            StyleRank.SS => 2,
            StyleRank.S => 1,
            _ => 0
        };

        return new ScorePresentation
        {
            Result = result,
            MissionText = "DEMO REEL  //  TOKEN MAY CRY",
            Timestamp = DateTimeOffset.Now,
            History = history,
            IsNewRecord = isNewRecord,
            BestScore = isNewRecord ? result.Score : Math.Max(result.Score, 420),
            Streak = streak,
            GenerationSeconds = metrics.GenerationSeconds,
            AssistantMessageCount = metrics.AssistantMessageCount,
            ToolCallCount = metrics.ToolCallCount,
            InputTokens = metrics.InputTokens,
            OutputTokens = metrics.OutputTokens
        };
    }

    // -------------------------------------------------------- in-window reveal

    private void PlayPresentation(ScorePresentation presentation)
    {
        var host = _demoMode ? GetDemoHost() : FindChatWindow(requireVisible: true);
        if (host is null) return;

        if (!host.IsVisible) host.Show();

        if (!ReferenceEquals(host, _attachedWindow))
        {
            DetachFromWindow();
            if (!AttachToWindow(host)) return;
        }

        var reveal = _reveal;
        if (reveal is null) return;

        reveal.Style = _settings.ResolvedStyle;
        reveal.Play(presentation);
        reveal.IsVisible = true;
    }

    private void UpdateRevealState()
    {
        var chat = FindChatWindow(requireVisible: false);
        if (chat is not null && _demoHost is not null && _demoHost.IsVisible)
        {
            _demoHost.Hide();
        }

        var host = chat ?? (_demoMode ? _demoHost : null);
        if (host is null)
        {
            if (_attachedWindow is not null) DetachFromWindow();
            return;
        }

        if (!host.IsVisible)
        {
            if (_reveal is { IsVisible: true }) _reveal.IsVisible = false;
            return;
        }

        if (!ReferenceEquals(host, _attachedWindow) || _reveal is null || !IsRevealStillAttached())
        {
            DetachFromWindow();
            if (!AttachToWindow(host)) return;
        }

        var reveal = _reveal;
        if (reveal is null) return;

        if (!reveal.IsPlaying)
        {
            if (reveal.IsVisible) reveal.IsVisible = false;
            if (ReferenceEquals(host, _demoHost) && _demoHost.IsVisible) _demoHost.Hide();
            return;
        }

        var windowVisible = host.IsVisible && host.WindowState != WindowState.Minimized;
        if (reveal.IsVisible != windowVisible) reveal.IsVisible = windowVisible;
    }

    /// <summary>
    /// Demo mode prefers a real ChatWindow; DevHost sessions have none, so a small preview
    /// host window is created just for the demo carousel. Normal installs never call this.
    /// </summary>
    private Window GetDemoHost()
    {
        var chat = FindChatWindow(requireVisible: true);
        if (chat is not null) return chat;

        if (_demoHost is null)
        {
            _demoHost = new Window
            {
                Width = 1020,
                Height = 820,
                MinWidth = 700,
                MinHeight = 560,
                Title = "Token May Cry · Chat Preview Host (DevHost)",
                WindowStartupLocation = WindowStartupLocation.CenterScreen,
                Background = new SolidColorBrush(Color.FromRgb(0x15, 0x16, 0x1C)),
                Content = new Grid()
            };
        }

        return _demoHost;
    }

    private bool IsRevealStillAttached()
    {
        if (_attachedWindow is null || _reveal is null) return false;
        if (_attachedPanel is not null) return _attachedPanel.Children.Contains(_reveal);
        if (_wrapper is not null) return ReferenceEquals(_attachedWindow.Content, _wrapper) && _wrapper.Children.Contains(_reveal);
        return false;
    }

    private bool AttachToWindow(Window window)
    {
        RankRevealControl reveal;
        try
        {
            reveal = CreateRevealControl();

            // ChatWindow.Content is a root Panel in current Everywhere builds: appending
            // the reveal last keeps the whole existing visual tree untouched and draws the
            // score card on top of the chat content, inside the same window.
            if (window.Content is Panel panel)
            {
                panel.Children.Add(reveal);
                _attachedPanel = panel;
            }
            else if (window.Content is Control existing)
            {
                var wrapper = new Grid();
                window.Content = null;
                wrapper.Children.Add(existing);
                wrapper.Children.Add(reveal);
                window.Content = wrapper;
                _wrapper = wrapper;
                _wrappedContent = existing;
            }
            else
            {
                return false;
            }

            _attachedWindow = window;
            _reveal = reveal;
            return true;
        }
        catch
        {
            DetachFromWindow();
            return false;
        }
    }

    private RankRevealControl CreateRevealControl() => new()
    {
        Width = RankRevealControl.StageWidth,
        Height = RankRevealControl.StageHeight,
        HorizontalAlignment = HorizontalAlignment.Right,
        VerticalAlignment = VerticalAlignment.Bottom,
        Margin = new Thickness(0, 0, RevealRightMarginDips, RevealBottomMarginDips),
        IsVisible = false,
        IsHitTestVisible = false,
        Style = _settings.ResolvedStyle
    };

    // ------------------------------------------------------------- mod settings

    private void RegisterSettings()
    {
        if (_context.Services.GetService(typeof(IModSettingsRegistry)) is not IModSettingsRegistry registry) return;
        try
        {
            _settingsRegistration = registry.Register(_context, BuildSettingsItems);
        }
        catch
        {
            _settingsRegistration = null;
        }
    }

    private SettingsItems BuildSettingsItems()
    {
        var styleItem = new SettingsSelectionItem
        {
            HeaderKey = new DynamicLocaleKey("评分卡风格"),
            DescriptionKey = new DynamicLocaleKey("选择评分卡的视觉风格：粉彩魔法少女（默认）或 DMC 硬派（红黑斜切）。切换后立即生效。"),
            ItemsSource =
            [
                new SettingsSelectionItem.Item(new DynamicLocaleKey("粉彩魔法少女 · 粉紫星光"), "magic", null),
                new SettingsSelectionItem.Item(new DynamicLocaleKey("DMC 硬派 · 红黑斜切"), "dmc", null)
            ],
            Value = TokenMayCrySettings.Normalize(_settings.Style)
        };

        // Observe the picker by weak polling in OnTick instead of subscribing to the
        // item's PropertyChanged event: the settings view is host-owned and may outlive
        // a hot unload, and an event handler here would pin this mod's load context.
        _styleItems.RemoveAll(static weak => !weak.TryGetTarget(out _));
        _styleItems.Add(new WeakReference<SettingsSelectionItem>(styleItem));

        var items = new SettingsItems();
        items.Add(styleItem);
        return items;
    }

    private void PollStyleSetting()
    {
        for (var i = _styleItems.Count - 1; i >= 0; i--)
        {
            if (!_styleItems[i].TryGetTarget(out var item))
            {
                _styleItems.RemoveAt(i);
                continue;
            }

            var value = item.Value as string;
            if (!string.Equals(TokenMayCrySettings.Normalize(value), TokenMayCrySettings.Normalize(_settings.Style), StringComparison.Ordinal))
            {
                OnStyleSettingChanged(value);
            }
        }
    }

    private void OnStyleSettingChanged(object? value)
    {
        _settings.SetStyle(value as string);
        TokenMayCrySettingsStore.Save(_context.DataDirectory, _settings);

        var style = _settings.ResolvedStyle;
        if (_reveal is not null)
        {
            _reveal.Style = style;
        }
    }

    private void DetachFromWindow()
    {
        var reveal = _reveal;
        _reveal = null;

        if (reveal is not null)
        {
            try
            {
                reveal.Stop();
                reveal.IsVisible = false;
                _attachedPanel?.Children.Remove(reveal);
                _wrapper?.Children.Remove(reveal);
            }
            catch
            {
                // The window may already be closing.
            }
        }

        if (_wrapper is not null && _attachedWindow is not null && _wrappedContent is not null)
        {
            try
            {
                if (ReferenceEquals(_attachedWindow.Content, _wrapper))
                {
                    _wrapper.Children.Remove(_wrappedContent);
                    _attachedWindow.Content = _wrappedContent;
                }
            }
            catch
            {
                // Best effort restore.
            }
        }

        _attachedWindow = null;
        _attachedPanel = null;
        _wrapper = null;
        _wrappedContent = null;
    }

    private static Window? FindChatWindow(bool requireVisible)
    {
        if (Application.Current?.ApplicationLifetime is not IClassicDesktopStyleApplicationLifetime desktop)
        {
            return null;
        }

        try
        {
            Window? fallback = null;
            foreach (var window in desktop.Windows)
            {
                if (window.GetType().FullName != ChatWindowTypeName) continue;
                if (window.IsVisible && window.WindowState != WindowState.Minimized)
                {
                    if (requireVisible) return window;
                    fallback ??= window;
                    return window;
                }

                fallback ??= window;
            }

            return requireVisible ? null : fallback;
        }
        catch
        {
            return null;
        }
    }

    // ---------------------------------------------------------------- teardown

    public async ValueTask DisposeAsync()
    {
        if (_disposed) return;
        _disposed = true;

        var settingsRegistration = Interlocked.Exchange(ref _settingsRegistration, null);
        if (settingsRegistration is not null)
        {
            try
            {
                await settingsRegistration.DisposeAsync().ConfigureAwait(false);
            }
            catch
            {
                // Best effort detach; the host may already be tearing views down.
            }
        }

        try
        {
            TokenMayCrySettingsStore.Save(_context.DataDirectory, _settings);
            TokenMayCryRecordStore.Save(_context.DataDirectory, _record);
        }
        catch
        {
            // Best effort flush only.
        }

        if (_context.StopReason == ModStopReason.Exit)
        {
            DisposeUi();
            return;
        }

        try
        {
            await Dispatcher.UIThread.InvokeAsync(DisposeUi);
        }
        catch
        {
            DisposeUi();
        }
    }

    private void DisposeUi()
    {
        _tickTimer?.Stop();
        _tickTimer = null;

        _pendingEvaluation?.Dispose();
        _pendingEvaluation = null;

        UnhookContext();
        DetachFromWindow();

        var demoHost = _demoHost;
        _demoHost = null;
        if (demoHost is not null)
        {
            try
            {
                demoHost.Close();
            }
            catch
            {
                // Preview host may already be closing with the host process.
            }
        }

        _currentContext = null;
        _scoredRounds.Clear();
        _styleItems.Clear();
    }
}