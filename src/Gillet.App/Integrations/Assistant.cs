using Avalonia.Controls;
using Gillet.App.Ui;
using Gillet.Core.Integrations;
using Gillet.Core.Services;
using static Gillet.App.Integrations.IntegrationForm;

namespace Gillet.App.Integrations;

internal static class Assistant
{
    private static readonly string[] Tones = ["Friendly", "Formal", "Professional", "Casual"];
    private static readonly string[] Languages = ["Auto", "Persian", "English"];
    private static Preferences Pref => Preferences.Default;

    public static Task<bool> Settings() => Show("OpenRouter", form =>
    {
        var store = Service<ISecureCredentialStore>();
        var api = Service<IMessageGenerationService>();
        var key = form.Input(L("Key"), secret: true);
        async Task<string> ReadAsync() => !string.IsNullOrWhiteSpace(key.Text) ? key.Text.Trim() :
            await Task.Run(store.Read, form.Token) ?? throw new ArgumentException();
        form.Button(L("Test"), async () =>
        {
            await api.CheckAsync(await ReadAsync(), form.Token);
            form.Message(L("Verified"));
        });
        form.Button(L("Remove"), async () =>
        {
            await Task.Run(() => store.Store(null), form.Token);
            Pref.Remove("ai.model");
            key.Text = "";
            form.Message(L("Removed"));
        });
        var model = form.Input(L("Model"), Pref.Get("ai.model", ""));
        form.Button(L("Browse"), async () =>
        {
            var models = await api.ModelsAsync(await ReadAsync(), form.Token);
            if (form.Token.IsCancellationRequested) return;
            await Show(L("Browse"), picker =>
            {
                var search = picker.Input(L("Search"));
                var results = new StackPanel();
                void Update()
                {
                    results.Children.Clear();
                    foreach (var id in models.Where(x => x.Contains(search.Text ?? "", StringComparison.OrdinalIgnoreCase)).Take(30))
                        results.Children.Add(Sheet.TextRow(id, Sheet.Accent, () => { model.Text = id; picker.Done(); }));
                }
                var debounce = new Avalonia.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
                debounce.Tick += (_, _) =>
                {
                    debounce.Stop();
                    if (!picker.Token.IsCancellationRequested) Update();
                };
                picker.Token.Register(debounce.Stop);
                search.TextChanged += (_, _) =>
                {
                    debounce.Stop();
                    if (!picker.Token.IsCancellationRequested) debounce.Start();
                };
                Update();
                picker.Add(results);
            });
        });
        var contacts = ContactsEnabled;
        string ContactLabel() => L(contacts ? "ContactsOn" : "ContactsOff");
        form.Option(ContactLabel(), () =>
        {
            contacts = !contacts;
            return Task.FromResult<string?>(ContactLabel());
        });
        var personalized = Personalized;
        string PersonalLabel() => L(personalized ? "PersonalOn" : "PersonalOff");
        form.Option(PersonalLabel(), () =>
        {
            personalized = !personalized;
            return Task.FromResult<string?>(PersonalLabel());
        });
        form.Note(L("ContactSharing"));
        var tone = Choice(form, "Tone", Tones);
        var language = Choice(form, "Language", Languages);
        var instructions = form.Input(L("Custom"), Pref.Get("ai.custom", ""), true);
        form.Button(L("Save"), async () =>
        {
            if (string.IsNullOrWhiteSpace(model.Text)) throw new ArgumentException();
            var credential = await ReadAsync();
            await Task.Run(() => store.Store(credential), form.Token);
            Pref.Set("ai.model", model.Text.Trim());
            Pref.Set("ai.contacts", contacts);
            Pref.Set("ai.personalized", personalized);
            Pref.Set("ai.Tone", tone());
            Pref.Set("ai.Language", language());
            Pref.Set("ai.custom", instructions.Text ?? "");
            form.Done();
        }, true);
    });

    private static Func<string> Choice(IntegrationForm form, string name, string[] options)
    {
        var current = Pref.Get("ai." + name, options[0]);
        string Caption() => L(name) + " · " + L(current);
        form.Option(Caption(), async () =>
        {
            var selected = await Choose(L(name), options.Select(L).ToArray());
            current = options.FirstOrDefault(x => L(x) == selected) ?? current;
            return Caption();
        });
        return () => current;
    }

    public static bool Configured => !string.IsNullOrEmpty(Pref.Get("ai.model", ""));

    public static bool ContactsEnabled => Pref.Get("ai.contacts", true);

    public static bool Personalized => Pref.Get("ai.personalized", true);

    public static async Task<string[]> Suggest(IReadOnlyList<ReplyTurn> turns, CancellationToken ct)
    {
        var instructions = Pref.Get("ai.custom", "");
        if (!string.IsNullOrWhiteSpace(instructions) && !MessageDetails.CanSuggest(instructions)) return [];
        var text = await Task.Run(() => ReplyContext.Build(turns, DateTime.Now), ct);
        if (text == null) return [];
        var language = Pref.Get("ai.Language", "Auto");
        var raw = await Generate(new WritingRequest(WritingMode.Reply, text,
            instructions, Pref.Get("ai.Tone", "Friendly"),
            language == "Auto" ? "Use my usual language with this person, otherwise match the latest message" : language), ct);
        return raw == null ? [] : ReplyDrafts.Parse(raw);
    }

    public static async Task<MessageDetails?> Details(string text, DateTime timestamp, CancellationToken ct)
    {
        if (!MessageDetails.CanSuggest(text)) return null;
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(5));
        try
        {
            var reference = FormattableString.Invariant($"Local SMS timestamp: {timestamp:yyyy-MM-dd HH:mm}.");
            var json = await Generate(new WritingRequest(WritingMode.Details, text, reference, "", ""), timeout.Token);
            return json == null ? null : MessageDetails.Parse(json);
        }
        catch (Exception) when (!ct.IsCancellationRequested)
        {
            // A missing key, busy model or malformed response must not prevent organizing the SMS.
            return null;
        }
    }

    private static async Task<string?> Generate(WritingRequest request, CancellationToken ct)
    {
        var model = Pref.Get("ai.model", "");
        if (string.IsNullOrEmpty(model)) return null;
        var store = Service<ISecureCredentialStore>();
        if (await Task.Run(store.Read, ct) is not { } key) return null;
        ct.ThrowIfCancellationRequested();
        return await Service<IMessageGenerationService>().GenerateAsync(key, model, request, ct);
    }
}
