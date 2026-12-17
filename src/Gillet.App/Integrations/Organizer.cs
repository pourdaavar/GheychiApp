using System.Globalization;
using Gillet.App.Ui;
using Gillet.App.Localization;
using Gillet.Core.Integrations;
using Gillet.Core.Services;
using static Gillet.App.Integrations.IntegrationForm;

namespace Gillet.App.Integrations;

internal static class Organizer
{
    private static IGoogleAuthorizationService Google => Service<IGoogleAuthorizationService>();

    public static async Task Settings()
    {
        var chosen = await Choose(L("Integrations"), "Google", "OpenRouter");
        if (chosen == "OpenRouter") await Assistant.Settings();
        if (chosen != "Google") return;
        await Show("Google", form =>
        {
            var account = Sheet.Label(Google.AccountName ?? L("Disconnected"), 15, Sheet.Ink);
            form.Add(account);
            foreach (var feature in Enum.GetValues<GoogleFeature>())
                form.Button(L("Connect") + " · " + feature, async () =>
                {
                    await Google.TokenAsync(feature);
                    account.Text = Google.AccountName;
                });
            form.Button(L("Disconnect"), async () =>
            {
                try { await Google.DisconnectAsync(); }
                finally { account.Text = Google.AccountName ?? L("Disconnected"); }
                form.Done();
            });
        });
    }

    public static async Task AddTask(string sms, MessageDetails? details)
    {
        var token = await Google.TokenAsync(GoogleFeature.Tasks);
        var draft = new TaskDraft(details?.Title ?? sms.Trim().Split('\n')[0].Trim(), sms, details?.Date);
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        await Service<IGoogleTasksService>().CreateAsync(token, "@default", draft, timeout.Token);
    }

    public static async Task Create(string sms, GoogleFeature feature, MessageDetails? details = null)
    {
        bool calendar = feature == GoogleFeature.Calendar;
        var tasks = Service<IGoogleTasksService>();
        var events = Service<IGoogleCalendarService>();
        var initialAccount = Google.AccountName;
        var id = Guid.NewGuid().ToString("N");
        var saved = await Show(L(calendar ? "Event" : "Task"), form =>
        {
            var account = Sheet.Label(initialAccount ?? L("SelectAccount"), 15, Sheet.Ink);
            form.Add(account);
            var title = form.Input(L("Title"), details?.Title ?? sms.Trim().Split('\n')[0].Trim());
            var notes = form.Input(L("Notes"), sms, true);
            var destination = new Destination(calendar ? "primary" : "@default", L(calendar ? "Primary" : "Default"));
            form.Option(destination.Name, async () =>
            {
                var access = await Google.TokenAsync(feature);
                account.Text = Google.AccountName;
                var list = calendar ? await events.CalendarsAsync(access, form.Token) : await tasks.ListsAsync(access, form.Token);
                if (form.Token.IsCancellationRequested) return null;
                var names = list.Select((item, i) => $"{i + 1} · {item.Name}").ToArray();
                var index = Array.IndexOf(names, await Choose(L("Destination"), names));
                if (index >= 0) destination = list[index];
                return destination.Name;
            });

            var location = calendar ? form.Input(L("Location"), details?.Location ?? "") : null;
            DateTime? due = details?.Date?.ToDateTime(TimeOnly.MinValue);
            var start = DateTime.Now.AddHours(1);
            start = (details?.Date ?? DateOnly.FromDateTime(start))
                .ToDateTime(details?.Time ?? new TimeOnly(start.Hour, 0));
            var end = start.AddHours(1);
            var allDay = false;
            int? reminder = null;
            var dates = Service<IDateFormattingService>();
            string Display(DateTime value) => dates.FormatDayHeader(value, DateTime.Now, CultureInfo.CurrentUICulture) +
                (calendar && !allDay ? " · " + dates.FormatMessageTime(value, CultureInfo.CurrentUICulture) : "");
            if (!calendar)
            {
                var label = form.Option(due is { } initial ? Display(initial) : L("Due"), async () =>
                {
                    if (await DateTimeSheets.PickDateAsync(DateTimeOffset.Now) is { } day) due = day;
                    return due is { } d ? Display(d) : L("Due");
                });
                form.Button(L("Clear"), () => { due = null; label.Text = L("Due"); return Task.CompletedTask; });
            }
            else
            {
                string Start() => L("Start") + " · " + Display(start);
                string End() => L("End") + " · " + Display(end);
                async Task<DateTime?> Pick(DateTime value)
                {
                    if (await DateTimeSheets.PickDateAsync(DateTimeOffset.Now) is not { } day) return null;
                    if (allDay) return day.Date.Add(value.TimeOfDay);
                    if (await DateTimeSheets.PickTimeAsync(value.Hour, value.Minute, DateTimeSheets.Is24Hour) is not { } time) return null;
                    return day.Date.AddHours(time.Hour).AddMinutes(time.Minute);
                }
                Avalonia.Controls.TextBlock? endLabel = null;
                var startLabel = form.Option(Start(), async () =>
                {
                    if (await Pick(start) is { } at)
                    {
                        end = at + (end - start);
                        start = at;
                        endLabel!.Text = End();
                    }
                    return Start();
                });
                endLabel = form.Option(End(), async () => { end = await Pick(end) ?? end; return End(); });
                form.Option(L("Timed"), () =>
                {
                    allDay = !allDay;
                    if (!allDay && end <= start) end = start.AddHours(1);
                    startLabel.Text = Start();
                    endLabel.Text = End();
                    return Task.FromResult<string?>(L(allDay ? "AllDay" : "Timed"));
                });
                form.Option(L("Reminder"), async () =>
                {
                    string[] options = [L("Reminder"), .. new[] { 10, 30, 60 }.Select(n => LocalizedNumbers.Number(n) + " " + L("Minutes"))];
                    var i = Array.IndexOf(options, await Choose(L("Reminder"), options));
                    if (i < 0) return null;
                    reminder = i switch { 1 => 10, 2 => 30, 3 => 60, _ => null };
                    return options[i];
                });
            }
            bool uncertain = false;
            form.Button(L("Save"), async () =>
            {
                var name = title.Text?.Trim();
                ArgumentException.ThrowIfNullOrWhiteSpace(name);
                var target = destination.Id;
                var body = notes.Text ?? "";
                var place = location?.Text ?? "";
                var eventDraft = calendar ? new EventDraft(name, body, place, start, end, allDay, reminder, id) : null;
                var taskDraft = new TaskDraft(name, body, due.HasValue ? DateOnly.FromDateTime(due.Value) : null);
                if (uncertain && !await Dialogs.AlertAsync(L("Save"), L("Unknown"), L("Retry"), Cancel)) return;
                if (OtpDetector.Find(name + "\n" + body + "\n" + place) != null &&
                    !await Dialogs.AlertAsync(L("Sensitive"), L("GoogleWarning"), L("Save"), Cancel)) return;
                var token = await Google.TokenAsync(feature);
                account.Text = Google.AccountName;
                form.Token.ThrowIfCancellationRequested();
                try
                {
                    if (eventDraft != null)
                        await events.CreateAsync(token, target, eventDraft, form.Token);
                    else
                        await tasks.CreateAsync(token, target, taskDraft, form.Token);
                    form.Done();
                }
                catch (SaveUnconfirmedException)
                {
                    uncertain = true;
                    if (form.Token.IsCancellationRequested) Toast.Show(L("Unknown"));
                    throw;
                }
            }, true);
        });
        if (saved) Toast.Show(L("Saved"));
    }
}
