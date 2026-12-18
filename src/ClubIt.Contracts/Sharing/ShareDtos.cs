using System.Text.Json;

namespace ClubIt.Contracts.Sharing;

/// <summary>Starts a new sharing group. <see cref="Coupons"/> is the creator's own coupon list (optional).</summary>
public record CreateShareRequest(string DisplayName, JsonElement? Coupons);

public record JoinShareRequest(string JoinCode, string DisplayName, JsonElement? Coupons);

public record ReplaceCouponsRequest(JsonElement Coupons);

public record UpdateShareMemberRequest(string DisplayName);

/// <summary>What a person gets when creating or joining: the secret token to keep on the phone, and the group.</summary>
public record ShareJoinedResponse(string Token, ShareGroupDto Group);

public record ShareGroupDto(string JoinCode, IReadOnlyList<ShareMemberDto> Members);

/// <summary>One person in the group. Coupons are returned only for the others, never echoed back for the caller.</summary>
public record ShareMemberDto(Guid Id, string DisplayName, bool IsMe, DateTime UpdatedAtUtc, JsonElement? Coupons);
