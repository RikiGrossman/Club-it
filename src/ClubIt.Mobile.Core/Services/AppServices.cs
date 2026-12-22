namespace ClubIt.Mobile.Core.Services;

/// <summary>Shell navigation, implemented by the MAUI app.</summary>
public interface INavigationService
{
    Task GoToAsync(string route, IDictionary<string, object>? parameters = null);
    Task GoBackAsync();
    Task ShowLoginAsync();
    Task ShowMainAsync();
}

/// <summary>User dialogs, implemented by the MAUI app.</summary>
public interface IDialogService
{
    Task AlertAsync(string title, string message);
    Task<bool> ConfirmAsync(string title, string message, string accept = "כן", string cancel = "ביטול");
}

/// <summary>The phone's clipboard, implemented by the MAUI app.</summary>
public interface IClipboardService
{
    Task SetTextAsync(string text);
}

/// <summary>Opens a redeem link in the club's app (deep link) or the browser.</summary>
public interface IUrlLauncher
{
    Task<bool> OpenAsync(string url);
}

public enum LocationStatus { Ok, PermissionDenied, Unavailable }

/// <summary>A one-off position reading. <see cref="Latitude"/> and <see cref="Longitude"/> are meaningful only when <see cref="Status"/> is Ok.</summary>
public record LocationResult(LocationStatus Status, double Latitude = 0, double Longitude = 0);

/// <summary>The phone's position, read only while the app is in use and never stored.</summary>
public interface IDeviceLocation
{
    Task<LocationResult> GetCurrentAsync();
}

public static class Routes
{
    public const string Login = "//login";
    public const string Home = "//main/home";
    public const string Settings = "//main/settings";
    public const string BenefitDetails = "benefit";
    public const string BenefitEdit = "benefit-edit";
    public const string Merchants = "merchants";
    public const string Terms = "terms";
    public const string Malls = "malls";

    public const string IdParameter = "id";
}
