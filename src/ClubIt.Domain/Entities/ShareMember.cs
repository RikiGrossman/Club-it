namespace ClubIt.Domain.Entities;

public class ShareMember
{
    public Guid Id { get; set; }
    public Guid GroupId { get; set; }
    public ShareGroup? Group { get; set; }

    /// <summary>Shown to the others next to this member's coupons.</summary>
    public required string DisplayName { get; set; }

    /// <summary>SHA-256 of the member's secret token. The token itself is never stored.</summary>
    public required string TokenHash { get; set; }

    /// <summary>The member's own coupons, a JSON array the server stores as is.</summary>
    public string CouponsJson { get; set; } = "[]";

    public DateTime CreatedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
}
