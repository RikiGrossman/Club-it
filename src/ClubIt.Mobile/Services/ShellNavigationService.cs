using ClubIt.Mobile.Core.Services;

namespace ClubIt.Mobile.Services;

public class ShellNavigationService(ICouponReminders? reminders = null) : INavigationService
{
    public Task GoToAsync(string route, IDictionary<string, object>? parameters = null) =>
        MainThread.InvokeOnMainThreadAsync(() =>
            parameters is null ? Shell.Current.GoToAsync(route) : Shell.Current.GoToAsync(route, parameters));

    public Task GoBackAsync() => MainThread.InvokeOnMainThreadAsync(() => Shell.Current.GoToAsync(".."));

    public async Task ShowLoginAsync()
    {
        // Signed out: the account's coupons are no longer this phone's to remind about.
        if (reminders is not null)
        {
            await reminders.UpdateAsync([]);
        }
        await MainThread.InvokeOnMainThreadAsync(() => Shell.Current.GoToAsync(Routes.Login));
    }

    public Task ShowMainAsync() => MainThread.InvokeOnMainThreadAsync(() => Shell.Current.GoToAsync(Routes.Home));
}
