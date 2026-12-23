using System.Text.Json;
using System.Text.Json.Nodes;

namespace ClubIt.Mobile.Core.Services;

/// <summary>What the Club it screens can ask the phone to do besides talking to the server.</summary>
public interface IHomeHost
{
    /// <summary>Opens the phone's share sheet with some text (a backup, an invite).</summary>
    Task ShareTextAsync(string subject, string text);

    /// <summary>Goes to the settings screen (account, household, sign out).</summary>
    Task OpenSettingsAsync();

    /// <summary>Opens a web link outside the page (the system browser or the club's app).</summary>
    Task OpenUrlAsync(Uri url);
}

/// <summary>
/// The other end of the Club it screens' bridge (the page lives in a WebView). The page sends one JSON message
/// per request, <c>{id, op, args}</c>; each gets one JSON answer back with the same <c>id</c>.
/// Plain strings both ways, so nothing depends on the WebView's own serialization.
/// </summary>
public class HomeBridge(
    IClubItApi api, ISessionStore session, IHomeHost host, IDeviceLocation? location = null, ICouponReminders? reminders = null)
{
    /// <summary>Handles one message from the page. Returns the JSON answer, or null if the message was not understood.</summary>
    public async Task<string?> HandleAsync(string message, CancellationToken cancellationToken = default)
    {
        JsonNode? root;
        try
        {
            root = JsonNode.Parse(message);
        }
        catch (JsonException)
        {
            return null;
        }

        if (root?["id"] is not { } idNode || root["op"]?.GetValue<string>() is not { } op)
        {
            return null;
        }

        var args = root["args"] as JsonObject ?? [];
        var answer = new JsonObject { ["id"] = idNode.DeepClone(), ["ok"] = false };

        try
        {
            switch (op)
            {
                case "wallet-get":
                    var wallet = await api.GetWalletAsync(cancellationToken);
                    answer["ok"] = true;
                    answer["userId"] = session.User?.Id.ToString() ?? "";
                    // The page keeps the wallet as a string in its cache, so it travels as one.
                    answer["data"] = wallet.Data?.GetRawText();
                    break;

                case "wallet-put":
                    using (var data = JsonDocument.Parse(args["data"]?.GetValue<string>() ?? "{}"))
                    {
                        await api.ReplaceWalletAsync(data.RootElement.Clone(), cancellationToken);
                    }
                    answer["ok"] = true;
                    break;

                case "share":
                    var (status, text) = await api.ShareCallAsync(
                        args["method"]?.GetValue<string>() ?? "",
                        args["path"]?.GetValue<string>() ?? "",
                        args["token"]?.GetValue<string>(),
                        args["body"]?.GetValue<string>(),
                        cancellationToken);
                    answer["ok"] = true;
                    answer["status"] = status;
                    answer["text"] = text;
                    break;

                case "locate":
                    // One position reading, only because the person pressed the button. It is not stored.
                    var where = location is null
                        ? new LocationResult(LocationStatus.Unavailable)
                        : await location.GetCurrentAsync();
                    answer["ok"] = true;
                    answer["status"] = where.Status switch
                    {
                        LocationStatus.Ok => "ok",
                        LocationStatus.PermissionDenied => "denied",
                        _ => "unavailable"
                    };
                    answer["lat"] = where.Latitude;
                    answer["lng"] = where.Longitude;
                    break;

                case "mall":
                    var (mallStatus, mallText) = await api.MallCallAsync(
                        args["method"]?.GetValue<string>() ?? "",
                        args["path"]?.GetValue<string>() ?? "",
                        args["body"]?.GetValue<string>(),
                        cancellationToken);
                    answer["ok"] = true;
                    answer["status"] = mallStatus;
                    answer["text"] = mallText;
                    break;

                case "reminders":
                    if (reminders is not null)
                    {
                        await reminders.UpdateAsync(CouponReminderPlan.Parse(args["coupons"]?.GetValue<string>()));
                        answer["ok"] = true;
                    }
                    break;

                case "send-text":
                    await host.ShareTextAsync(args["subject"]?.GetValue<string>() ?? "", args["text"]?.GetValue<string>() ?? "");
                    answer["ok"] = true;
                    break;

                case "whoami":
                    // Who is signed in on this phone and how, so the page can show it.
                    answer["ok"] = session.User is not null;
                    answer["name"] = session.User?.DisplayName ?? "";
                    answer["email"] = session.User?.Email ?? "";
                    answer["household"] = session.User?.HouseholdName ?? "";
                    answer["method"] = session.LoginMethod ?? "";
                    break;

                case "open-url":
                    // Only plain web links: the page must not be able to launch other apps through this.
                    if (Uri.TryCreate(args["url"]?.GetValue<string>(), UriKind.Absolute, out var url)
                        && url.Scheme is "http" or "https")
                    {
                        await host.OpenUrlAsync(url);
                        answer["ok"] = true;
                    }
                    break;

                case "open-settings":
                    await host.OpenSettingsAsync();
                    answer["ok"] = true;
                    break;
            }
        }
        catch (Exception e) when (e is ApiException or JsonException or InvalidOperationException or FormatException)
        {
            answer["ok"] = false;
            answer["error"] = e is ApiException api2 ? api2.UserMessage : "הפעולה לא הצליחה.";
        }

        return answer.ToJsonString();
    }
}
