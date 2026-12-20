namespace ClubIt.Domain.Entities;

/// <summary>
/// A person's own coupons and club picks from the Club it screens, kept with their account
/// so they follow them to a new phone. The server stores the JSON as is.
/// </summary>
public class UserWallet
{
    /// <summary>The account this wallet belongs to (also the key: one wallet per account).</summary>
    public Guid UserId { get; set; }

    public string DataJson { get; set; } = "{}";

    public DateTime UpdatedAtUtc { get; set; }
}
