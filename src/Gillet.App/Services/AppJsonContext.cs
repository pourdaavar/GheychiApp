using System.Text.Json.Serialization;
using Gillet.Core.Models;
using Gillet.Core.Scheduling;
using Gillet.Core.Spam;

namespace Gillet.App.Services;

// The reflection serializer builds its readers at run time (generated and JIT-compiled code) and cannot run under
// Native AOT; these are compiled in. Drafts are read on the UI thread before the first frame. Same JSON as before.
[JsonSerializable(typeof(List<MessageDraft>))]
[JsonSerializable(typeof(List<ScheduledMessage>))]
[JsonSerializable(typeof(SpamModelRelease))]
[JsonSerializable(typeof(List<string>))]
internal sealed partial class AppJsonContext : JsonSerializerContext;
