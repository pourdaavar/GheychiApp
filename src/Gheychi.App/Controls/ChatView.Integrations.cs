using Avalonia.Input;
using Gheychi.App.Integrations;
using Gheychi.App.Ui;
using Gheychi.Core.Integrations;

namespace Gheychi.App.Controls;

public partial class ChatView
{
    private void OnCreateTask(object? sender, TappedEventArgs e) => Organize(GoogleFeature.Tasks);
    private void OnCreateEvent(object? sender, TappedEventArgs e) => Organize(GoogleFeature.Calendar);

    private async void Organize(GoogleFeature feature)
    {
        if (_targetMessage is not { } message) return;
        await DismissSelectionOverlayAsync();
        try { await Organizer.Create(message.Body, feature); }
        catch (Exception ex) { Toast.Show(IntegrationForm.Error(ex)); }
    }

    private void OnWriteAI(object? sender, TappedEventArgs e) => Write(false);
    private void OnReplyAI(object? sender, TappedEventArgs e) => Write(true);

    private async void Write(bool reply)
    {
        if (Vm is not { CanReply: true } vm) return;
        var thread = vm.Thread;
        var draft = vm.Draft;
        var context = reply ? string.Join("\n", vm.Messages.Where(m => m.IsSelected && !m.IsHeld)
            .OrderBy(m => m.Timestamp).Select(m => IntegrationForm.L(m.IsOutgoing ? "Me" : "Them") + ": " + m.Body)) : null;
        if (reply && string.IsNullOrWhiteSpace(context)) return;
        CloseEmojiPanel();
        ReleaseInputFocus();
        try
        {
            var result = await Assistant.Generate(draft, context);
            if (result == null || vm != Vm || vm.Thread != thread || vm.Draft != draft) return;
            if (reply) vm.ExitSelectionMode();
            vm.Draft = result;
        }
        catch (Exception ex) { Toast.Show(IntegrationForm.Error(ex)); }
    }
}
