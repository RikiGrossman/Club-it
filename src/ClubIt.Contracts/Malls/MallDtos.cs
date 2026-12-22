using ClubIt.Contracts.Benefits;
using ClubIt.Contracts.Merchants;

namespace ClubIt.Contracts.Malls;

/// <param name="DistanceMeters">Distance from the queried position; null when no position was given.</param>
public record MallDto(
    int Id,
    string Name,
    string? City,
    string? Address,
    double Latitude,
    double Longitude,
    int RadiusMeters,
    double? DistanceMeters);

/// <summary>Sent in a request body, not in the URL, so the position does not end up in access logs.</summary>
public record NearbyMallsRequest(double Latitude, double Longitude);

public record CreateMallRequest(
    string Name,
    string? City,
    string? Address,
    double Latitude,
    double Longitude,
    int? RadiusMeters);

/// <summary>A store in a mall by its merchant name and the other names it is known by, for matching against benefits kept on the phone.</summary>
public record MallStoreDto(string Name, IReadOnlyList<string> Aliases);

/// <summary>Public information (no benefits, nothing about the person): which stores a mall has.</summary>
public record MallStoresDto(MallDto Mall, IReadOnlyList<MallStoreDto> Stores, string Disclaimer);

public record MallBranchBenefitsDto(BranchDto Branch, string MerchantName, IReadOnlyList<BenefitDto> Benefits);

/// <summary>
/// The branches of a mall that have a currently valid benefit from the household's clubs.
/// <paramref name="Disclaimer"/> must be shown with the list: the benefits are information entered
/// by users, not a promise by Club it, and are subject to the club's terms.
/// </summary>
public record MallBenefitsDto(MallDto Mall, IReadOnlyList<MallBranchBenefitsDto> Branches, string Disclaimer);
