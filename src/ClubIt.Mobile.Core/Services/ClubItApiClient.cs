using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using ClubIt.Contracts;
using ClubIt.Contracts.Auth;
using ClubIt.Contracts.Benefits;
using ClubIt.Contracts.Categories;
using ClubIt.Contracts.Clubs;
using ClubIt.Contracts.Households;
using ClubIt.Contracts.Malls;
using ClubIt.Contracts.Merchants;
using ClubIt.Contracts.Wallet;

namespace ClubIt.Mobile.Core.Services;

/// <param name="server">
/// Supplies the API address per request, so changing it takes effect immediately. When null,
/// <paramref name="http"/>'s <see cref="HttpClient.BaseAddress"/> is used.
/// </param>
public class ClubItApiClient(HttpClient http, ISessionStore session, IServerSettings? server = null) : IClubItApi
{
    private const string NoServerMessage = "לא הוגדרה כתובת שרת. הזינו אותה במסך הכניסה.";
    private const string TimeoutMessage = "השרת לא ענה בזמן. אם הוא היה כבוי, ייתכן שהוא עדיין מתעורר – נסו שוב בעוד רגע.";

    public static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    /// <summary>Raised when the server rejects the stored token, so the app can return to the login screen.</summary>
    public event EventHandler? SessionExpired;

    public Task<AuthResponse> RegisterAsync(RegisterRequest request, CancellationToken cancellationToken = default) =>
        SendAsync<AuthResponse>(HttpMethod.Post, "api/auth/register", request, cancellationToken);

    public Task<AuthResponse> LoginAsync(LoginRequest request, CancellationToken cancellationToken = default) =>
        SendAsync<AuthResponse>(HttpMethod.Post, "api/auth/login", request, cancellationToken);

    public Task ForgotPasswordAsync(ForgotPasswordRequest request, CancellationToken cancellationToken = default) =>
        SendAsync<object?>(HttpMethod.Post, "api/auth/forgot-password", request, cancellationToken);

    public Task ResetPasswordAsync(ResetPasswordRequest request, CancellationToken cancellationToken = default) =>
        SendAsync<object?>(HttpMethod.Post, "api/auth/reset-password", request, cancellationToken);

    public Task<AuthResponse> GoogleLoginAsync(GoogleLoginRequest request, CancellationToken cancellationToken = default) =>
        SendAsync<AuthResponse>(HttpMethod.Post, "api/auth/google", request, cancellationToken);

    public Task ReportGoogleFailureAsync(GoogleSignInFailureRequest request, CancellationToken cancellationToken = default) =>
        SendAsync<object?>(HttpMethod.Post, "api/auth/google-failure", request, cancellationToken);

    public Task DeleteAccountAsync(CancellationToken cancellationToken = default) =>
        SendAsync<object?>(HttpMethod.Delete, "api/account", null, cancellationToken);

    public Task<WalletDto> GetWalletAsync(CancellationToken cancellationToken = default) =>
        SendAsync<WalletDto>(HttpMethod.Get, "api/wallet", null, cancellationToken);

    public Task ReplaceWalletAsync(JsonElement data, CancellationToken cancellationToken = default) =>
        SendAsync<object?>(HttpMethod.Put, "api/wallet", new ReplaceWalletRequest(data), cancellationToken);

    public Task<(int Status, string Text)> ShareCallAsync(
        string method, string path, string? shareToken, string? body, CancellationToken cancellationToken = default)
    {
        // Only the sharing endpoints, with no query string and no way out of that path.
        if (!System.Text.RegularExpressions.Regex.IsMatch(path ?? "", "^/api/share(/[a-z]+)?$")
            || method is not ("GET" or "POST" or "PUT" or "DELETE"))
        {
            return Task.FromResult((0, ""));
        }

        return RawCallAsync(method, path!, shareToken, body, cancellationToken);
    }

    public Task<(int Status, string Text)> MallCallAsync(
        string method, string path, string? body, CancellationToken cancellationToken = default)
    {
        // Only the public mall endpoints; the position goes in the POST body, never in the address.
        var allowed = (method, path) switch
        {
            ("GET", "/api/malls") => true,
            ("POST", "/api/malls/nearby") => true,
            ("GET", var p) when p is not null && System.Text.RegularExpressions.Regex.IsMatch(p, @"^/api/malls/\d{1,9}/stores$") => true,
            _ => false
        };
        return allowed ? RawCallAsync(method, path, null, body, cancellationToken) : Task.FromResult((0, ""));
    }

    private async Task<(int Status, string Text)> RawCallAsync(
        string method, string path, string? shareToken, string? body, CancellationToken cancellationToken)
    {
        var baseAddress = server?.BaseAddress ?? http.BaseAddress;
        if (baseAddress is null)
        {
            return (0, "");
        }

        using var request = new HttpRequestMessage(new HttpMethod(method), new Uri(baseAddress, path.TrimStart('/')));
        if (!string.IsNullOrEmpty(shareToken))
        {
            request.Headers.Add("X-Share-Token", shareToken);
        }
        if (!string.IsNullOrEmpty(body) && method is "POST" or "PUT")
        {
            request.Content = new StringContent(body, System.Text.Encoding.UTF8, "application/json");
        }

        try
        {
            using var response = await http.SendAsync(request, cancellationToken);
            return ((int)response.StatusCode, await response.Content.ReadAsStringAsync(cancellationToken));
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException && !cancellationToken.IsCancellationRequested)
        {
            return (0, "");
        }
    }

    public Task<IReadOnlyList<ClubDto>> GetClubsAsync(CancellationToken cancellationToken = default) =>
        SendAsync<IReadOnlyList<ClubDto>>(HttpMethod.Get, "api/clubs", null, cancellationToken);

    public Task<IReadOnlyList<CategoryDto>> GetCategoriesAsync(CancellationToken cancellationToken = default) =>
        SendAsync<IReadOnlyList<CategoryDto>>(HttpMethod.Get, "api/categories", null, cancellationToken);

    public Task<HouseholdDto> GetHouseholdAsync(CancellationToken cancellationToken = default) =>
        SendAsync<HouseholdDto>(HttpMethod.Get, "api/household", null, cancellationToken);

    public Task<IReadOnlyList<ClubDto>> GetHouseholdClubsAsync(CancellationToken cancellationToken = default) =>
        SendAsync<IReadOnlyList<ClubDto>>(HttpMethod.Get, "api/household/clubs", null, cancellationToken);

    public Task<AuthResponse> JoinHouseholdAsync(JoinHouseholdRequest request, CancellationToken cancellationToken = default) =>
        SendAsync<AuthResponse>(HttpMethod.Post, "api/household/join", request, cancellationToken);

    public Task<IReadOnlyList<ClubDto>> UpdateHouseholdClubsAsync(IReadOnlyList<int> clubIds, CancellationToken cancellationToken = default) =>
        SendAsync<IReadOnlyList<ClubDto>>(HttpMethod.Put, "api/household/clubs", new UpdateHouseholdClubsRequest(clubIds), cancellationToken);

    public Task<IReadOnlyList<BenefitDto>> SearchBenefitsAsync(string query, int? branchId, CancellationToken cancellationToken = default)
    {
        var url = $"api/benefits/search?q={Uri.EscapeDataString(query)}";
        if (branchId is { } id)
        {
            url += $"&branchId={id}";
        }
        return SendAsync<IReadOnlyList<BenefitDto>>(HttpMethod.Get, url, null, cancellationToken);
    }

    public Task<IReadOnlyList<BenefitDto>> GetEntertainmentBenefitsAsync(int? clubId, CancellationToken cancellationToken = default) =>
        SendAsync<IReadOnlyList<BenefitDto>>(
            HttpMethod.Get, clubId is { } id ? $"api/benefits/entertainment?clubId={id}" : "api/benefits/entertainment", null, cancellationToken);

    public Task<IReadOnlyList<MallDto>> GetMallsAsync(CancellationToken cancellationToken = default) =>
        SendAsync<IReadOnlyList<MallDto>>(HttpMethod.Get, "api/malls", null, cancellationToken);

    public Task<IReadOnlyList<MallDto>> GetNearbyMallsAsync(double latitude, double longitude, CancellationToken cancellationToken = default) =>
        SendAsync<IReadOnlyList<MallDto>>(HttpMethod.Post, "api/malls/nearby", new NearbyMallsRequest(latitude, longitude), cancellationToken);

    public Task<MallBenefitsDto> GetMallBenefitsAsync(int mallId, CancellationToken cancellationToken = default) =>
        SendAsync<MallBenefitsDto>(HttpMethod.Get, $"api/malls/{mallId}/benefits", null, cancellationToken);

    public Task<BenefitDto> GetBenefitAsync(int id, CancellationToken cancellationToken = default) =>
        SendAsync<BenefitDto>(HttpMethod.Get, $"api/benefits/{id}", null, cancellationToken);

    public Task<BenefitDto> CreateBenefitAsync(SaveBenefitRequest request, CancellationToken cancellationToken = default) =>
        SendAsync<BenefitDto>(HttpMethod.Post, "api/benefits", request, cancellationToken);

    public Task<BenefitDto> UpdateBenefitAsync(int id, SaveBenefitRequest request, CancellationToken cancellationToken = default) =>
        SendAsync<BenefitDto>(HttpMethod.Put, $"api/benefits/{id}", request, cancellationToken);

    public Task DeleteBenefitAsync(int id, CancellationToken cancellationToken = default) =>
        SendAsync<object?>(HttpMethod.Delete, $"api/benefits/{id}", null, cancellationToken);

    public Task<IReadOnlyList<MerchantDto>> SearchMerchantsAsync(string? query, CancellationToken cancellationToken = default) =>
        SendAsync<IReadOnlyList<MerchantDto>>(
            HttpMethod.Get, $"api/merchants?q={Uri.EscapeDataString(query ?? string.Empty)}", null, cancellationToken);

    public Task<MerchantDto> CreateMerchantAsync(CreateMerchantRequest request, CancellationToken cancellationToken = default) =>
        SendAsync<MerchantDto>(HttpMethod.Post, "api/merchants", request, cancellationToken);

    public Task<MerchantDto> UpdateMerchantAsync(int id, UpdateMerchantRequest request, CancellationToken cancellationToken = default) =>
        SendAsync<MerchantDto>(HttpMethod.Put, $"api/merchants/{id}", request, cancellationToken);

    public Task<IReadOnlyList<BranchDto>> GetBranchesAsync(int merchantId, CancellationToken cancellationToken = default) =>
        SendAsync<IReadOnlyList<BranchDto>>(HttpMethod.Get, $"api/merchants/{merchantId}/branches", null, cancellationToken);

    public Task<BranchDto> CreateBranchAsync(int merchantId, CreateBranchRequest request, CancellationToken cancellationToken = default) =>
        SendAsync<BranchDto>(HttpMethod.Post, $"api/merchants/{merchantId}/branches", request, cancellationToken);

    private async Task<T> SendAsync<T>(HttpMethod method, string url, object? body, CancellationToken cancellationToken)
    {
        var baseAddress = server?.BaseAddress ?? http.BaseAddress
            ?? throw new ApiException(HttpStatusCode.ServiceUnavailable, NoServerMessage);

        using var request = new HttpRequestMessage(method, new Uri(baseAddress, url));
        if (session.Token is { } token)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }
        if (body is not null)
        {
            request.Content = JsonContent.Create(body, body.GetType(), options: JsonOptions);
        }

        HttpResponseMessage response;
        try
        {
            response = await http.SendAsync(request, cancellationToken);
        }
        catch (TaskCanceledException e) when (!cancellationToken.IsCancellationRequested)
        {
            // HttpClient.Timeout elapsed; the caller did not cancel.
            throw new ApiException(HttpStatusCode.RequestTimeout, TimeoutMessage, null, e);
        }
        catch (HttpRequestException e)
        {
            throw new ApiException(HttpStatusCode.ServiceUnavailable, "אין חיבור לשרת. בדקו את החיבור לאינטרנט ונסו שוב.", null, e);
        }

        using (response)
        {
            if (!response.IsSuccessStatusCode)
            {
                throw await ToExceptionAsync(response, cancellationToken);
            }

            if (response.StatusCode == HttpStatusCode.NoContent || typeof(T) == typeof(object))
            {
                return default!;
            }

            return (await response.Content.ReadFromJsonAsync<T>(JsonOptions, cancellationToken))!;
        }
    }

    private async Task<ApiException> ToExceptionAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        var isAuthCall = response.RequestMessage?.RequestUri?.AbsolutePath.Contains("/api/auth/", StringComparison.Ordinal) == true;
        if (response.StatusCode == HttpStatusCode.Unauthorized && !isAuthCall)
        {
            SessionExpired?.Invoke(this, EventArgs.Empty);
        }

        ProblemResponse? problem = null;
        try
        {
            problem = await response.Content.ReadFromJsonAsync<ProblemResponse>(JsonOptions, cancellationToken);
        }
        catch (JsonException)
        {
            // Not a problem-details body; fall back to a generic message.
        }

        var message = problem?.Title ?? response.StatusCode switch
        {
            HttpStatusCode.Unauthorized => "יש להתחבר מחדש.",
            HttpStatusCode.NotFound => "הפריט לא נמצא.",
            HttpStatusCode.TooManyRequests => "יותר מדי ניסיונות. נסו שוב בעוד דקה.",
            _ => "אירעה שגיאה. נסו שוב."
        };

        return new ApiException(response.StatusCode, message, problem?.Errors?.AsReadOnly());
    }
}
