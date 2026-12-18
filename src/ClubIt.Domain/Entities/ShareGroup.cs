namespace ClubIt.Domain.Entities;

/// <summary>
/// A group of people who show each other their own coupons ("Club it" wallet sharing).
/// It has no accounts: people join with <see cref="JoinCode"/>, and each member holds a secret token.
/// </summary>
public class ShareGroup
{
    public Guid Id { get; set; }

    /// <summary>Code another person enters to join the group.</summary>
    public required string JoinCode { get; set; }

    public DateTime CreatedAtUtc { get; set; }

    public ICollection<ShareMember> Members { get; set; } = new List<ShareMember>();
}
