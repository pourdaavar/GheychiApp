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
        var tone = Choice(form, "Tone", Tones);
        var language = Choice(form, "Language", Languages);
        var instructions = form.Input(L("Custom"), Pref.Get("ai.custom", ""), true);
        form.Button(L("Save"), async () =>
        {
            if (string.IsNullOrWhiteSpace(model.Text)) throw new ArgumentException();
            var credential = await ReadAsync();
            await Task.Run(() => store.Store(credential), form.Token);
            Pref.Set("ai.model", model.Text.Trim());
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

    public static async Task<string?> Generate(string draft, string? conversation)
    {
        var store = Service<ISecureCredentialStore>();
        var model = Pref.Get("ai.model", "");
        var key = string.IsNullOrEmpty(model) ? null : await Task.Run(store.Read);
        if (key == null)
        {
            if (!await Settings()) return null;
            model = Pref.Get("ai.model", "");
            key = await Task.Run(store.Read);
            if (key == null || string.IsNullOrEmpty(model)) return null;
        }

        var mode = WritingMode.Reply;
        if (conversation == null)
        {
            var modes = string.IsNullOrWhiteSpace(draft) ? new[] { WritingMode.Write } :
                [WritingMode.Write, WritingMode.Rewrite, WritingMode.Shorten];
            var choice = await Choose(L("Assistant"), modes.Select(x => L(x.ToString())).ToArray());
            if (choice == Cancel || choice == null) return null;
            mode = modes.First(x => L(x.ToString()) == choice);
        }

        string? accepted = null;
        await Show(L(mode.ToString()), form =>
        {
            form.Note(L("Share") + " · " + model);
            var input = form.Input(L("Preview"), conversation ?? (mode == WritingMode.Write ? "" : draft), true);
            var instructions = form.Input(L("Instructions"), Pref.Get("ai.custom", ""), true);
            var tone = Choice(form, "Tone", Tones);
            var language = Choice(form, "Language", Languages);
            form.Button(L("Generate"), async () =>
            {
                var request = new WritingRequest(mode, input.Text ?? "", instructions.Text ?? "", tone(),
                    language() == "Auto" ? "Match the input language" : language());
                var content = request.Text + "\n" + request.Instructions;
                if ((OtpDetector.Find(content) != null || content.Count(char.IsDigit) >= 6) &&
                    !await Dialogs.AlertAsync(L("Sensitive"), L("Warning"), L("Generate"), Cancel)) return;
                bool again;
                do
                {
                    again = false;
                    var result = await Service<IMessageGenerationService>().GenerateAsync(key, model, request, form.Token);
                    if (form.Token.IsCancellationRequested) return;
                    await Show(L("Review"), review =>
                    {
                        var text = review.Input(L("Draft"), result, true);
                        review.Button(L("Use"), () =>
                        {
                            if (string.IsNullOrWhiteSpace(text.Text)) throw new ArgumentException();
                            accepted = text.Text;
                            review.Done();
                            return Task.CompletedTask;
                        }, true);
                        review.Button(L("Again"), () => { again = true; review.Done(); return Task.CompletedTask; });
                    });
                } while (again && !form.Token.IsCancellationRequested);
                if (accepted != null) form.Done();
            }, true);
        });
        return accepted;
    }
}
