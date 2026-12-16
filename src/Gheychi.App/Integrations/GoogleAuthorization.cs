#if !GOOGLE_PLAY
using Android.Accounts;
using Android.Content;
using Android.Gms.Auth.Api.Identity;
using Android.Gms.Common.Apis;
using Android.Runtime;
using Gheychi.Core.Integrations;
using GmsTask = Android.Gms.Tasks.Task;

namespace Gheychi.App.Integrations;

internal sealed class GoogleAuthorization : IGoogleAuthorizationService
{
    private const int PickAccount = 7521, Consent = 7522;
    private const string Prefix = "https://www.googleapis.com/auth/";
    private static readonly string[] Tasks = [Prefix + "tasks"];
    private static readonly string[] Calendars = [Prefix + "calendar.events", Prefix + "calendar.calendarlist.readonly"];
    private static TaskCompletionSource<Intent>? pending;
    private static int pendingCode;
    private static Android.App.Activity Activity => Platform.CurrentActivity ?? throw new System.OperationCanceledException();
    public string? AccountName => Preferences.Default.Get<string?>("plus.google", null);

    private static async Task<Intent> Launch(int code, Action open)
    {
        if (pending != null) throw new InvalidOperationException();
        pendingCode = code;
        pending = new(TaskCreationOptions.RunContinuationsAsynchronously);
        try
        {
            open();
            return await pending.Task.WaitAsync(TimeSpan.FromMinutes(5));
        }
        finally { pending = null; }
    }

    internal static void Result(int code, Intent? result)
    {
        if (code != pendingCode || pending == null) return;
        if (result == null) pending.TrySetCanceled();
        else pending.TrySetResult(result);
    }

    private sealed class Completion : Java.Lang.Object, Android.Gms.Tasks.IOnCompleteListener
    {
        public readonly TaskCompletionSource<Java.Lang.Object?> Source = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public void OnComplete(GmsTask task)
        {
            if (task.IsSuccessful) Source.TrySetResult(task.Result);
            else if (task.IsCanceled) Source.TrySetCanceled();
            else Source.TrySetException(new HttpRequestException(null, null, System.Net.HttpStatusCode.Unauthorized));
        }
    }

    private static Task<Java.Lang.Object?> Await(GmsTask task)
    {
        var completion = new Completion();
        task.AddOnCompleteListener(completion);
        return completion.Source.Task.WaitAsync(TimeSpan.FromSeconds(60));
    }

    public async Task<string> TokenAsync(GoogleFeature feature)
    {
        var name = AccountName;
        if (name == null)
        {
            var choice = await Launch(PickAccount, () => Activity.StartActivityForResult(
                AccountManager.NewChooseAccountIntent(null, null, ["com.google"], null, null, null, null), PickAccount));
            name = choice.GetStringExtra(AccountManager.KeyAccountName) ?? throw new System.OperationCanceledException();
        }
        var client = Identity.GetAuthorizationClient(Activity)!;
        var scopes = feature == GoogleFeature.Tasks ? Tasks : Calendars;
        var request = AuthorizationRequest.InvokeBuilder()!.SetAccount(new Account(name, "com.google"))!
            .SetRequestedScopes(scopes.Select(s => new Scope(s)).ToList())!.Build();
        var result = (await Await(client.Authorize(request)!))!.JavaCast<AuthorizationResult>()!;
        if (result.HasResolution)
        {
            var intent = await Launch(Consent, () => Activity.StartIntentSenderForResult(
                result.PendingIntent!.IntentSender, Consent, null, 0, 0, 0));
            result = client.GetAuthorizationResultFromIntent(intent)!;
        }
        if (string.IsNullOrEmpty(result.AccessToken) || !scopes.All(s => result.GrantedScopes!.Contains(s)))
            throw new HttpRequestException(null, null, System.Net.HttpStatusCode.Forbidden);
        Preferences.Default.Set("plus.google", name);
        Preferences.Default.Set("plus." + feature, true);
        return result.AccessToken;
    }

    public async Task DisconnectAsync()
    {
        if (AccountName is not { } name) return;
        var scopes = new List<Scope>();
        if (Preferences.Default.Get("plus.Tasks", false)) scopes.AddRange(Tasks.Select(s => new Scope(s)));
        if (Preferences.Default.Get("plus.Calendar", false)) scopes.AddRange(Calendars.Select(s => new Scope(s)));
        var request = RevokeAccessRequest.InvokeBuilder()!.SetAccount(new Account(name, "com.google"))!
            .SetScopes(scopes)!.Build();
        try { await Await(Identity.GetAuthorizationClient(Activity)!.RevokeAccess(request)!); }
        finally
        {
            Preferences.Default.Remove("plus.google");
            Preferences.Default.Remove("plus.Tasks");
            Preferences.Default.Remove("plus.Calendar");
        }
    }
}
#endif
