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
        Preferences.Default.Get(SmartKey, Vm?.Thread.IsContact == true && Assistant.ContactsEnabled) && Assistant.Configured;
    private CancellationTokenSource? _chatWork;
    private DispatcherTimer? _idle;
    private ChatMessage? _replyTarget;
    private CancellationTokenSource? _replyRequest;
    private ChatMessage? _pressedReplyTarget;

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
        ChangeReplyTarget(null);
    }

    private void ChangeReplyTarget(ChatMessage? next)
    {
        if (ReferenceEquals(_replyTarget, next)) return;
        _idle?.Stop();
        _replyRequest?.Cancel();
        _replyRequest = null;
        if (_replyTarget != null) _replyTarget.Suggestions = [];
        _replyTarget = next;
        _pressedReplyTarget = null;
    }

    private void OnChatMessagesChanged(object? sender, System.Collections.Specialized.NotifyCollectionChangedEventArgs e)
        => QueueSuggestions();

    private void QueueSuggestions()
    {
        if (_closing || !AppBuildFeatures.IntegrationsEnabled) return;
        var latest = Vm?.Messages.LastOrDefault();
        if (!Composer.IsVisible || latest is not { IsOutgoing: false, IsHeld: false } || !SmartEnabled)
        {
            ChangeReplyTarget(null);
            return;
        }
        ChangeReplyTarget(latest);
        if (_replyRequest != null || latest.Suggestions.Length > 0) return;
        if (_idle == null)
        {
            _idle = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(450) };
            _idle.Tick += (_, _) => SuggestLatest();
        }
        _idle.Stop();
        _idle.Start();
    }

    private async void SuggestLatest()
    {
        _idle?.Stop();
        if (_closing || _replyRequest != null || !IsEffectivelyVisible || !SmartEnabled || !Composer.IsVisible ||
            Platform.CurrentActivity == null || IsSearching || Vm is not { IsSelectionMode: false } vm ||
            _replyTarget is not { } msg || vm.Messages.LastOrDefault() != msg ||
            !MessageDetails.CanSuggest(msg.Body) || MessagesList.Scroll is not { } scroll) return;

        var index = vm.Items.Count - 1;
        while (index >= 0 && vm.Items[index] != msg) index--;
        if (index < 0 || MessagesList.ContainerFromIndex(index) is not { } row ||
            row.TranslatePoint(default, scroll) is not { } pos ||
            pos.Y + row.Bounds.Height <= 0 || pos.Y >= scroll.Viewport.Height) return;

        using var request = new CancellationTokenSource();
        _replyRequest = request;
        try
        {
            // Snapshot before awaiting. Never include the composer, pending sends, or another thread.
            var turns = vm.Messages.TakeLast(Assistant.Personalized ? 25 : 1)
                .Where(m => !m.IsHeld && !m.HasFailed && !m.IsUnconfirmed &&
                            (!m.IsOutgoing || m.IsSent || m.IsDelivered))
                .Select(m => new ReplyTurn(m.Body, m.IsOutgoing, m.Timestamp)).ToArray();
            var replies = await Assistant.Suggest(turns, request.Token);
            if (request.IsCancellationRequested || vm.Messages.LastOrDefault() != msg ||
                !SmartEnabled || !Composer.IsVisible) return;
            msg.Suggestions = replies;
            if (_followTail && replies.Length > 0) StickToBottomSoon();
        }
        catch (Exception ex)
        {
            if (!request.IsCancellationRequested) Toast.Show(Error(ex));
        }
        finally
        {
            if (ReferenceEquals(request, _replyRequest)) _replyRequest = null;
        }
    }

    private void ChooseReply(ChatViewModel vm, string choice, bool edit)
    {
        if (_closing || IsSearching || !Composer.IsVisible || !vm.CanReply ||
            _replyTarget is not { ShowSuggestion: true } msg || _pressedReplyTarget != msg ||
            vm.Messages.LastOrDefault() != msg || !msg.Suggestions.Contains(choice)) return;
        _pressedReplyTarget = null;
        if (edit)
        {
            vm.Draft = ReplyDrafts.Append(vm.Draft, choice);
            MessageEntry.Focus();
            MessageEntry.CaretIndex = vm.Draft.Length;
            return;
        }
        if (vm.IsUnsettled(choice))
        {
            Toast.Show(Localization.LocalizationManager.Instance["Chat_StillSendingTitle"]);
            return;
        }
        vm.SendSuggestedReply(msg, choice);
        ScrollToEnd();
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
