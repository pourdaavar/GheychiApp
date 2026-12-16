using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Gheychi.App.Localization;
using Gheychi.App.Ui;
using Gheychi.Core.Integrations;

namespace Gheychi.App.Integrations;

internal sealed class IntegrationForm
{
    public static string L(string key) => LocalizationManager.Instance["Plus_" + key];
    public static T Service<T>() where T : class => IPlatformApplication.Current!.Services.GetRequiredService<T>();
    public static string Cancel => LocalizationManager.Instance["Chat_Cancel"];
    public static Task<string?> Choose(string title, params string[] values) =>
        Dialogs.ActionSheetAsync(title, Cancel, null, values);

    private readonly StackPanel body;
    private readonly TextBlock status = Sheet.Label("", 14, Sheet.Danger);
    private readonly CancellationTokenSource stop = new();
    private readonly Action<bool> finish;
    private bool busy;
    public CancellationToken Token => stop.Token;
    public void Done() => finish(true);

    private IntegrationForm(string title, Action<bool> close)
    {
        body = Sheet.CardBody(title);
        finish = close;
    }

    public static async Task<bool> Show(string title, Action<IntegrationForm> build)
    {
        IntegrationForm? form = null;
        return await Sheet.ShowAsync<bool>(close =>
        {
            form = new(title, close);
            build(form);
            form.body.Children.Add(form.status);
            form.body.Children.Add(Sheet.Button(Cancel, false, () => close(false)));
            return new ScrollViewer { Content = form.body, MaxHeight = Sheet.MaxBodyHeight() };
        }, false, onClosing: () => form?.stop.Cancel());
    }

    public void Add(Control control) => body.Children.Add(control);
    public void Note(string value) => body.Children.Add(Sheet.Label(value, 14, Sheet.Soft));

    public TextBox Input(string name, string text = "", bool multi = false, bool secret = false)
    {
        Note(name);
        var field = new TextBox
        {
            Text = text, AcceptsReturn = multi, PasswordChar = secret ? '●' : '\0',
            TextWrapping = multi ? TextWrapping.Wrap : TextWrapping.NoWrap,
            Foreground = Sheet.Ink, FontFamily = AppFonts.Regular, FontSize = 15,
            MinHeight = multi ? 80 : 40, MaxHeight = 155
        };
        field.Classes.Add("plain");
        body.Children.Add(new Border { Background = Sheet.Field, Padding = new Thickness(10, 3),
            CornerRadius = new CornerRadius(12), Child = field });
        return field;
    }

    public TextBlock Option(string caption, Func<Task<string?>> change)
    {
        var label = Sheet.Label(caption, 15, Sheet.Accent, true);
        body.Children.Add(Sheet.Tappable(label, () => Run(async () =>
        {
            if (await change() is { } value) label.Text = value;
        })));
        return label;
    }

    public void Button(string label, Func<Task> action, bool primary = false) =>
        body.Children.Add(Sheet.Button(label, primary, () => Run(action)));

    public void Message(string message) => status.Text = message;

    private async void Run(Func<Task> action)
    {
        if (busy || Token.IsCancellationRequested) return;
        busy = true;
        Message(L("Working"));
        try
        {
            await action();
            if (status.Text == L("Working")) Message("");
        }
        catch (Exception ex) { Message(Error(ex)); }
        finally { busy = false; }
    }

    public static string Error(Exception ex) => L(ex switch
    {
        SaveUnconfirmedException => "Unknown",
        HttpRequestException { StatusCode: System.Net.HttpStatusCode.Unauthorized or System.Net.HttpStatusCode.Forbidden } => "Auth",
        HttpRequestException { StatusCode: System.Net.HttpStatusCode.TooManyRequests } => "Limit",
        HttpRequestException { StatusCode: System.Net.HttpStatusCode.PaymentRequired } => "Credits",
        OperationCanceledException => "Stopped",
        ArgumentException => "Invalid",
        _ => "Failed"
    });
}
