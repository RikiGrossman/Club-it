using System.Collections.ObjectModel;
using ClubIt.Contracts.Malls;
using ClubIt.Mobile.Core.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace ClubIt.Mobile.Core.ViewModels;

/// <summary>The benefits of one branch of the mall, shown under a heading with the store and branch name.</summary>
public class MallBranchGroup(string title, IEnumerable<BenefitItemViewModel> items)
    : ObservableCollection<BenefitItemViewModel>(items)
{
    public string Title { get; } = title;
}

/// <summary>
/// "In the mall" screen: finds the mall the phone is in (position read once, only while the app is open,
/// and not stored) and lists the stores there that have a benefit from the household's clubs.
/// When no mall is detected, or location is off, the mall can be picked from the list.
/// </summary>
public partial class MallBenefitsViewModel(
    IClubItApi api,
    IDeviceLocation location,
    INavigationService navigation,
    TimeProvider timeProvider) : ViewModelBase
{
    public ObservableCollection<MallDto> Malls { get; } = [];
    public ObservableCollection<MallBranchGroup> Groups { get; } = [];

    [ObservableProperty]
    public partial MallDto? SelectedMall { get; set; }

    /// <summary>Why a mall was not detected, or what the list below shows.</summary>
    [ObservableProperty]
    public partial string StatusText { get; set; } = string.Empty;

    /// <summary>The server's mandatory notice; shown whenever benefits are listed.</summary>
    [ObservableProperty]
    public partial string Disclaimer { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool IsEmpty { get; set; }

    [ObservableProperty]
    public partial bool IsRefreshing { get; set; }

    private bool _loading;

    partial void OnSelectedMallChanged(MallDto? value)
    {
        if (!_loading && value is not null)
        {
            _ = SelectMallCommand.ExecuteAsync(value);
        }
    }

    /// <summary>Loads the mall list and tries to detect the mall the phone is in.</summary>
    public async Task LoadAsync()
    {
        _loading = true;
        try
        {
            await RunAsync(async () =>
            {
                var malls = await api.GetMallsAsync();
                Malls.Clear();
                foreach (var mall in malls)
                {
                    Malls.Add(mall);
                }

                var result = await location.GetCurrentAsync();
                MallDto? detected = null;
                if (result.Status == LocationStatus.Ok)
                {
                    detected = (await api.GetNearbyMallsAsync(result.Latitude, result.Longitude)).FirstOrDefault();
                }

                if (detected is not null)
                {
                    SelectedMall = Malls.FirstOrDefault(m => m.Id == detected.Id) ?? detected;
                    await ShowMallAsync(SelectedMall);
                    return;
                }

                SelectedMall = null;
                Groups.Clear();
                Disclaimer = string.Empty;
                IsEmpty = false;
                StatusText = result.Status switch
                {
                    LocationStatus.PermissionDenied => "לא ניתנה הרשאת מיקום, לכן לא ניתן לזהות קניון אוטומטית. אפשר לבחור קניון מהרשימה.",
                    LocationStatus.Unavailable => "לא הצלחנו לקבל את המיקום. אפשר לבחור קניון מהרשימה.",
                    _ => Malls.Count == 0
                        ? "עוד לא נוספו קניונים."
                        : "לא זוהה קניון בקרבתך. אפשר לבחור קניון מהרשימה."
                };
            });
        }
        finally
        {
            _loading = false;
            IsRefreshing = false;
        }
    }

    [RelayCommand]
    private async Task RefreshAsync() => await LoadAsync();

    [RelayCommand]
    private async Task SelectMallAsync(MallDto mall) => await RunAsync(() => ShowMallAsync(mall));

    private async Task ShowMallAsync(MallDto mall)
    {
        var result = await api.GetMallBenefitsAsync(mall.Id);
        var today = DateOnly.FromDateTime(timeProvider.GetLocalNow().DateTime);

        Groups.Clear();
        foreach (var branch in result.Branches)
        {
            var title = string.IsNullOrWhiteSpace(branch.Branch.Name) || branch.Branch.Name == branch.MerchantName
                ? branch.MerchantName
                : $"{branch.MerchantName} · {branch.Branch.Name}";
            Groups.Add(new MallBranchGroup(title, branch.Benefits.Select(b => new BenefitItemViewModel(b, today))));
        }

        Disclaimer = result.Disclaimer;
        IsEmpty = Groups.Count == 0;
        StatusText = IsEmpty
            ? $"אין כרגע הטבות בתוקף ב{mall.Name} מהמועדונים שלכם."
            : $"הטבות ב{mall.Name}";
    }

    [RelayCommand]
    private async Task OpenBenefitAsync(BenefitItemViewModel item) =>
        await navigation.GoToAsync(Routes.BenefitDetails, new Dictionary<string, object> { [Routes.IdParameter] = item.Id });
}
