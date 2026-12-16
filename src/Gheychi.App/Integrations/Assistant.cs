using Avalonia.Controls;
using Gheychi.App.Ui;
using Gheychi.Core.Integrations;
using Gheychi.Core.Services;
using static Gheychi.App.Integrations.IntegrationForm;

namespace Gheychi.App.Integrations;

internal static class Assistant
{
    private static readonly string[] Tones = ["Friendly", "Formal", "Professional", "Casual"];
    private static readonly string[] Languages = ["Auto", "Persian", "English"];
    private static Preferences Pref => Preferences.Default;

    public static Task Settings() => Show("OpenRouter", form =>
    {
        var store = Service<ISecureCredentialStore>();
        var api = Service<IMessageGenerationService>();
        var key = form.Input(L("Key"), secret: true);
        string Read() => !string.IsNullOrWhiteSpace(key.Text) ? key.Text.Trim() :
            store.Read() ?? throw new ArgumentException();
        form.Button(L("Test"), async () =>
        {
            await api.CheckAsync(Read(), form.Token);
            form.Message(L("Verified"));
        });
        form.Button(L("Remove"), () =>
        {
            store.Store(null);
            key.Text = "";
            form.Message(L("Removed"));
            return Task.CompletedTask;
        });
        var model = form.Input(L("Model"), Pref.Get("ai.model", ""));
        form.Button(L("Browse"), async () =>
        {
            var models = await api.ModelsAsync(Read(), form.Token);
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
                search.TextChanged += (_, _) => Update();
                Update();
                picker.Add(results);
            });
        });
        var tone = Choice(form, "Tone", Tones);
        var language = Choice(form, "Language", Languages);
        var instructions = form.Input(L("Custom"), Pref.Get("ai.custom", ""), true);
        form.Button(L("Save"), () =>
        {
            if (string.IsNullOrWhiteSpace(model.Text)) throw new ArgumentException();
            store.Store(Read());
            Pref.Set("ai.model", model.Text.Trim());
            Pref.Set("ai.Tone", tone());
            Pref.Set("ai.Language", language());
            Pref.Set("ai.custom", instructions.Text ?? "");
            form.Done();
            return Task.CompletedTask;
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
        if (store.Read() == null || string.IsNullOrEmpty(Pref.Get("ai.model", "")))
            await Settings();
        if (store.Read() is not { } key || Pref.Get("ai.model", "") is not { Length: > 0 } model) return null;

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
