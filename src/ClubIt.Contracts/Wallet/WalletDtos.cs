using System.Text.Json;

namespace ClubIt.Contracts.Wallet;

/// <summary>The signed-in person's wallet. <see cref="Data"/> is null until something was saved.</summary>
public record WalletDto(JsonElement? Data, DateTime? UpdatedAtUtc);

public record ReplaceWalletRequest(JsonElement Data);
