using ClubIt.Contracts.Auth;
using ClubIt.Contracts.Benefits;
using ClubIt.Contracts.Categories;
using ClubIt.Contracts.Clubs;
using ClubIt.Contracts.Households;
using ClubIt.Contracts.Malls;
using ClubIt.Contracts.Merchants;
using ClubIt.Contracts.Wallet;

namespace ClubIt.Mobile.Core.Services;

/// <summary>Typed client for the Club it API. The app never talks to the database directly.</summary>
public interface IClubItApi
{
    Task<AuthResponse> RegisterAsync(RegisterRequest request, CancellationToken cancellationToken = default);
    Task<AuthResponse> LoginAsync(LoginRequest request, CancellationToken cancellationToken = default);
    Task ForgotPasswordAsync(ForgotPasswordRequest request, CancellationToken cancellationToken = default);
    Task ResetPasswordAsync(ResetPasswordRequest request, CancellationToken cancellationToken = default);
    Task<AuthResponse> GoogleLoginAsync(GoogleLoginRequest request, CancellationToken cancellationToken = default);

    /// <summary>Tells the server why "Sign in with Google" did not finish on this phone (for its log).</summary>
    Task ReportGoogleFailureAsync(GoogleSignInFailureRequest request, CancellationToken cancellationToken = default);

    /// <summary>Deletes the signed-in account and its data on the server.</summary>
    Task DeleteAccountAsync(CancellationToken cancellationToken = default);

    /// <summary>The signed-in person's coupons and club picks, kept with the account.</summary>
    Task<WalletDto> GetWalletAsync(CancellationToken cancellationToken = default);
    Task ReplaceWalletAsync(System.Text.Json.JsonElement data, CancellationToken cancellationToken = default);

    /// <summary>
    /// A call to the coupon-sharing endpoints (<c>/api/share</c>) for the Club it screens. Returns the status
    /// and body as they came (status 0 when there was no connection) instead of throwing.
    /// </summary>
    Task<(int Status, string Text)> ShareCallAsync(string method, string path, string? shareToken, string? body, CancellationToken cancellationToken = default);

    /// <summary>
    /// A call to the public mall endpoints (the list, "nearby" and a mall's stores) for the Club it screens.
    /// Same shape as <see cref="ShareCallAsync"/>; anything else is refused with status 0.
    /// </summary>
    Task<(int Status, string Text)> MallCallAsync(string method, string path, string? body, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ClubDto>> GetClubsAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<CategoryDto>> GetCategoriesAsync(CancellationToken cancellationToken = default);

    Task<HouseholdDto> GetHouseholdAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<ClubDto>> GetHouseholdClubsAsync(CancellationToken cancellationToken = default);
    /// <summary>Moves the signed-in person to another household by its invite code. Returns the new session.</summary>
    Task<AuthResponse> JoinHouseholdAsync(JoinHouseholdRequest request, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<ClubDto>> UpdateHouseholdClubsAsync(IReadOnlyList<int> clubIds, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<BenefitDto>> SearchBenefitsAsync(string query, int? branchId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<BenefitDto>> GetEntertainmentBenefitsAsync(int? clubId, CancellationToken cancellationToken = default);
    Task<BenefitDto> GetBenefitAsync(int id, CancellationToken cancellationToken = default);
    Task<BenefitDto> CreateBenefitAsync(SaveBenefitRequest request, CancellationToken cancellationToken = default);
    Task<BenefitDto> UpdateBenefitAsync(int id, SaveBenefitRequest request, CancellationToken cancellationToken = default);
    Task DeleteBenefitAsync(int id, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<MallDto>> GetMallsAsync(CancellationToken cancellationToken = default);
    /// <summary>Malls whose area contains the position, nearest first. The server does not store the position.</summary>
    Task<IReadOnlyList<MallDto>> GetNearbyMallsAsync(double latitude, double longitude, CancellationToken cancellationToken = default);
    Task<MallBenefitsDto> GetMallBenefitsAsync(int mallId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<MerchantDto>> SearchMerchantsAsync(string? query, CancellationToken cancellationToken = default);
    Task<MerchantDto> CreateMerchantAsync(CreateMerchantRequest request, CancellationToken cancellationToken = default);
    Task<MerchantDto> UpdateMerchantAsync(int id, UpdateMerchantRequest request, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<BranchDto>> GetBranchesAsync(int merchantId, CancellationToken cancellationToken = default);
    Task<BranchDto> CreateBranchAsync(int merchantId, CreateBranchRequest request, CancellationToken cancellationToken = default);
}
