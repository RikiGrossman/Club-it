using ClubIt.Mobile.Core.ViewModels;

namespace ClubIt.Mobile.Pages;

public partial class MallBenefitsPage : ContentPage
{
	private readonly MallBenefitsViewModel _viewModel;

	public MallBenefitsPage(MallBenefitsViewModel viewModel)
	{
		InitializeComponent();
		BindingContext = _viewModel = viewModel;
	}

	protected override async void OnAppearing()
	{
		base.OnAppearing();

		// The position is read each time the screen opens, so it follows the person into another mall.
		await _viewModel.LoadAsync();
	}
}
