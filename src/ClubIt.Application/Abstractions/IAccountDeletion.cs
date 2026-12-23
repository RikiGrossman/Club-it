using ClubIt.Contracts.Auth;

namespace ClubIt.Application.Abstractions;

/// <summary>Deletes an account and the personal data kept with it.</summary>
public interface IAccountDeletion
{
    /// <summary>Deletes the signed-in person's account.</summary>
    Task DeleteAsync(Guid userId, CancellationToken cancellationToken = default);

    /// <summary>For someone without the app: emails a code that proves the address is theirs.</summary>
    Task SendCodeAsync(DeletionCodeRequest request, CancellationToken cancellationToken = default);

    Task DeleteWithCodeAsync(DeleteAccountWithCodeRequest request, CancellationToken cancellationToken = default);
}
