using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Gillet.App.Integrations;
using Gillet.App.Ui;
using Gillet.App.ViewModels;
using Gillet.Core.Integrations;
using Gillet.Core.Services;
using static Gillet.App.Integrations.IntegrationForm;

namespace Gillet.App.Controls;

public partial class ChatView
{
    private string SmartKey => $"ai.chat.{Vm?.Thread.ThreadId}";
    private bool SmartEnabled => AppBuildFeatures.IntegrationsEnabled && Vm?.Thread.ThreadId > 0 &&
        Preferences.Default.Get(SmartKey, false) && Assistant.Configured;
    private CancellationTokenSource? _chatWork;
    private DispatcherTimer? _idle;
    private bool _suggesting;
    private bool _suggestionFailed;

    private async void OnSmartTapped(object? sender, TappedEventArgs e)
    {
        MenuMotion.Close(HeaderMenuOverlay);
        if (Vm is not { } vm) return;
        var key = SmartKey;
        try
        {
            var enable = !SmartEnabled;
            if (enable)
            {
                if (!Assistant.Configured && !await Assistant.Settings()) return;
                if (!await Dialogs.AlertAsync(L("SmartOn"), L("SmartConsent"), L("Enable"), Cancel)) return;
            }
            if (key != SmartKey || _closing) return;
            Preferences.Default.Set(key, enable);
            ResetSmartChat();
            foreach (var message in vm.Messages)
            {
                message.Suggestion = null;
                message.SuggestionRequested = false;
            }
            if (enable) QueueSuggestions();
        }
        catch (Exception ex) { Toast.Show(Error(ex)); }
    }

    private void ResetSmartChat()
    {
        ClearTaskSwipe();
        _idle?.Stop();
        _chatWork?.Cancel();
        _chatWork?.Dispose();
        _chatWork = null;
        _suggesting = _suggestionFailed = false;
    }

    private void QueueSuggestions()
    {
        if (_closing || !AppBuildFeatures.IntegrationsEnabled || _suggesting || !SmartEnabled) return;
        if (_idle == null)
        {
            _idle = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(450) };
            _idle.Tick += (_, _) => SuggestVisible();
        }
        _idle.Stop();
        _idle.Start();
    }

    private ChatMessage? NextVisible(ChatViewModel vm)
    {
        if (MessagesList.Scroll is not { } scroll) return null;
        for (int i = Math.Min(MessagesList.LastVisibleIndex, vm.Items.Count - 1);
             i >= Math.Max(0, MessagesList.FirstVisibleIndex); i--)
        {
            if (vm.Items[i] is not ChatMessage { IsOutgoing: false, IsHeld: false, SuggestionRequested: false } msg ||
                MessagesList.ContainerFromIndex(i) is not { } row ||
                row.TranslatePoint(default, scroll) is not { } pos ||
                pos.Y + row.Bounds.Height <= 0 || pos.Y >= scroll.Viewport.Height) continue;
            msg.SuggestionRequested = true;
            if (MessageDetails.CanSuggest(msg.Body)) return msg;
        }
        return null;
    }

    private async void SuggestVisible()
    {
        _idle?.Stop();
        if (_closing || _suggesting || !IsEffectivelyVisible || !SmartEnabled || !Composer.IsVisible ||
            Platform.CurrentActivity == null || IsSearching || Vm is not { IsSelectionMode: false } vm ||
            NextVisible(vm) is not { } msg) return;
        var ct = (_chatWork ??= new()).Token;
        _suggesting = true;
        try
        {
            var reply = await Assistant.Suggest(msg.Body, ct);
            if (ct.IsCancellationRequested || !SmartEnabled || !Composer.IsVisible) return;
            msg.Suggestion = reply;
            if (_followTail && reply != null) StickToBottomSoon();
        }
        catch (Exception ex)
        {
            if (!ct.IsCancellationRequested && !_suggestionFailed)
            {
                _suggestionFailed = true;
                Toast.Show(Error(ex));
            }
        }
        finally
        {
            if (!ct.IsCancellationRequested)
            {
                _suggesting = false;
                if (!_suggestionFailed) QueueSuggestions();
            }
        }
    }

    private readonly HorizontalSwipeTracker _taskSwipe = new(9);
    private Control? _swipeBubble;
    private bool _armed;
    private bool _savingTask;
    private const double SaveDistance = 68;

    private void BeginTaskSwipe(PointerPressedEventArgs e)
    {
        ClearTaskSwipe();
        if (!AppBuildFeatures.IntegrationsEnabled || _closing || _savingTask || _stoppedFling ||
            _pressInBackEdge || IsTextSelected || IsSearching || Vm?.IsSelectionMode != false ||
            e.Source is not Visual source) return;
        _swipeBubble = source.GetSelfAndVisualAncestors().OfType<Control>()
            .FirstOrDefault(c => c.Tag is "bubble" && c.DataContext is ChatMessage { IsHeld: false });
        if (_swipeBubble != null) _taskSwipe.Begin(_pressPoint.X, _pressPoint.Y);
    }

    private void MoveTaskSwipe(PointerEventArgs e)
    {
        if (_swipeBubble is not { } bubble || _holdFired || !ReferenceEquals(e.Pointer, _pressPointer)) return;
        var pos = e.GetPosition(this);
        var dx = pos.X - _pressPoint.X;
        var dragging = _taskSwipe.IsDragging;
        if (!_taskSwipe.Move(pos.X, pos.Y, Math.Sign(dx))) return;
        if (!dragging)
        {
            _pressMoved = true;
            e.Pointer.Capture(MessagesList);
            SwipeHint.IsVisible = true;
        }
        e.Handled = true;
        var ready = Math.Abs(dx) >= SaveDistance;
        if (ready && !_armed) TriggerHaptic(global::Android.Views.FeedbackConstants.LongPress);
        _armed = ready;
        SwipeLabel.Text = L(ready ? "ReleaseTask" : "SwipeTask");
        bubble.RenderTransform = new TranslateTransform(Math.Clamp(_taskSwipe.Offset, -80, 80), 0);
    }

    private void ClearTaskSwipe()
    {
        if (_swipeBubble != null) _swipeBubble.RenderTransform = null;
        _swipeBubble = null;
        _taskSwipe.Reset();
        _armed = false;
        SwipeHint.IsVisible = false;
    }

    private void EndTaskSwipe(object? sender, PointerReleasedEventArgs e)
    {
        if (!ReferenceEquals(e.Pointer, _pressPointer)) return;
        var message = _swipeBubble?.DataContext as ChatMessage;
        var commit = _armed && Math.Abs(e.GetPosition(this).X - _pressPoint.X) >= SaveDistance;
        if (_taskSwipe.IsDragging) e.Handled = _holdFired = true;
        ClearTaskSwipe();
        if (commit && !_closing && message != null && Vm is { IsSelectionMode: false } vm &&
            vm.Messages.Contains(message)) SaveTask(message);
    }

    private async void SaveTask(ChatMessage message)
    {
        if (_savingTask || message.TaskSaved) { Toast.Show(L("AlreadyTask")); return; }
        if (OtpDetector.Find(message.Body) != null) { Toast.Show(L("PrivateTask")); return; }
        if (!Preferences.Default.Get("plus.Tasks", false)) { Toast.Show(L("ConnectTasks")); return; }
        _savingTask = true;
        try
        {
            Toast.Show(L("AddingTask"));
            var details = SmartEnabled ? await Assistant.Details(message.Body, message.Timestamp, default) : null;
            await Organizer.AddTask(message.Body, details);
            message.TaskSaved = true;
            Toast.Show(L("TaskAdded"));
        }
        catch (Exception ex) { Toast.Show(Error(ex)); }
        finally { _savingTask = false; }
    }

    private void OnCreateTask(object? sender, TappedEventArgs e) => Organize(GoogleFeature.Tasks);
    private void OnCreateEvent(object? sender, TappedEventArgs e) => Organize(GoogleFeature.Calendar);

    private async void Organize(GoogleFeature feature)
    {
        if (_targetMessage is not { } message) return;
        var ct = (_chatWork ??= new()).Token;
        await DismissSelectionOverlayAsync();
        try
        {
            MessageDetails? details = null;
            if (SmartEnabled && MessageDetails.CanSuggest(message.Body))
            {
                Toast.Show(L("Working"));
                details = await Assistant.Details(message.Body, message.Timestamp, ct);
            }
            if (!ct.IsCancellationRequested) await Organizer.Create(message.Body, feature, details);
        }
        catch (Exception ex) { if (!ct.IsCancellationRequested) Toast.Show(Error(ex)); }
    }
}
