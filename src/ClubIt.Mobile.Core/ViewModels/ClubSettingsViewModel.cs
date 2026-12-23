using System.Collections.ObjectModel;
using ClubIt.Contracts;
using ClubIt.Contracts.Auth;
using ClubIt.Contracts.Clubs;
using ClubIt.Contracts.Households;
using ClubIt.Mobile.Core.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace ClubIt.Mobile.Core.ViewModels;

/// <summary>Settings: which clubs the household has, household invite code and sign-out.</summary>
public partial class ClubSettingsViewModel(
    IClubItApi api,
    ISessionStore session,
    INavigationService navigation,
    IDialogService dialogs,
    IClipboardService clipboard,
    ILocalData? localData = null) : ViewModelBase
{
    public ObservableCollection<SelectableClub> Clubs { get; } = [];

    [ObservableProperty]
    public partial HouseholdDto? Household { get; set; }

    /// <summary>The invite code the person typed (or pasted) to move to another household.</summary>
    [ObservableProperty]
    public partial string JoinCode { get; set; } = string.Empty;

    public string UserName => session.User?.DisplayName ?? string.Empty;

    public static string ClubTypeName(ClubType type) => type switch
    {
        ClubType.CreditCard => "כרטיס אשראי",
        ClubType.ConsumerClub => "מועדון צרכנות",
        ClubType.WorkersCommittee => "ועד עובדים",
        _ => type.ToString()
    };

    public async Task LoadAsync()
    {
        await RunAsync(async () =>
        {
            var allClubs = api.GetClubsAsync();
            var householdClubs = api.GetHouseholdClubsAsync();
            var household = api.GetHouseholdAsync();
            await Task.WhenAll(allClubs, householdClubs, household);

            var selected = householdClubs.Result.Select(c => c.Id).ToHashSet();
            Clubs.Clear();
            foreach (var club in allClubs.Result.OrderBy(c => c.Type).ThenBy(c => c.Name))
            {
                Clubs.Add(new SelectableClub(club, selected.Contains(club.Id)));
            }
            Household = household.Result;
        });
        OnPropertyChanged(nameof(UserName));
    }

    [RelayCommand]
    private async Task SaveAsync()
    {
        var clubIds = Clubs.Where(c => c.IsSelected).Select(c => c.Item.Id).ToList();
        if (await RunAsync(() => api.UpdateHouseholdClubsAsync(clubIds)))
        {
            await dialogs.AlertAsync("נשמר", clubIds.Count == 0
                ? "לא סומנו מועדונים, ולכן החיפוש לא יחזיר הטבות."
                : $"סומנו {clubIds.Count} מועדונים למשק הבית.");
        }
    }

    /// <summary>Copies the household's invite code, so it can be sent to a partner.</summary>
    [RelayCommand]
    private async Task CopyInviteCodeAsync()
    {
        if (Household is null)
        {
            return;
        }

        await clipboard.SetTextAsync(Household.InviteCode);
        await dialogs.AlertAsync("הקוד הועתק", $"הקוד {Household.InviteCode} הועתק. אפשר להדביק אותו בהודעה לבן או לבת הזוג.");
    }

    /// <summary>Moves this account to the household with the typed code (e.g. a partner's), after a confirmation.</summary>
    [RelayCommand]
    private async Task JoinHouseholdAsync()
    {
        var code = JoinCode.Trim();
        if (code.Length == 0)
        {
            ErrorMessage = "יש להזין או להדביק את קוד ההצטרפות.";
            return;
        }

        if (!await dialogs.ConfirmAsync(
                "מעבר למשק בית אחר",
                "החשבון יעבור למשק הבית עם הקוד הזה, ותראו את המועדונים וההטבות שלו. הקופונים שלכם נשארים אצלכם. להמשיך?",
                "המשך"))
        {
            return;
        }

        AuthResponse? auth = null;
        if (await RunAsync(async () => auth = await api.JoinHouseholdAsync(new JoinHouseholdRequest(code))))
        {
            await session.SaveAsync(auth!, session.LoginMethod);
            JoinCode = string.Empty;
            await LoadAsync();
            await dialogs.AlertAsync("הצטרפתם", $"עברתם למשק הבית \"{auth!.User.HouseholdName}\".");
        }
    }

    [RelayCommand]
    private Task OpenTermsAsync() => navigation.GoToAsync(Routes.Terms);

    /// <summary>Deletes the account for good, after two confirmations, and clears what this phone kept of it.</summary>
    [RelayCommand]
    private async Task DeleteAccountAsync()
    {
        if (!await dialogs.ConfirmAsync(
                "מחיקת החשבון",
                "יימחקו לתמיד: פרטי החשבון, הקופונים (גם ששיתפתם) ובחירת המועדונים. אם אין אף אחד אחר במשק הבית, גם הוא יימחק.",
                "המשך")
            || !await dialogs.ConfirmAsync("בטוחים?", "אי אפשר לשחזר חשבון שנמחק.", "מחיקה לצמיתות"))
        {
            return;
        }

        if (await RunAsync(() => api.DeleteAccountAsync()))
        {
            await session.ClearAsync();
            if (localData is not null)
            {
                await localData.ClearAsync();
            }
            await navigation.ShowLoginAsync();
            await dialogs.AlertAsync("החשבון נמחק", "החשבון והנתונים נמחקו.");
        }
    }

    [RelayCommand]
    private async Task SignOutAsync()
    {
        if (await dialogs.ConfirmAsync("התנתקות", "להתנתק מהחשבון?", "התנתקות"))
        {
            await session.ClearAsync();
            await navigation.ShowLoginAsync();
        }
    }
}
