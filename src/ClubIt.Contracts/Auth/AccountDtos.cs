namespace ClubIt.Contracts.Auth;

/// <summary>Asks for a code to be emailed, to delete the account from the web page. The answer never reveals whether the address is registered.</summary>
public record DeletionCodeRequest(string Email);

/// <summary>Deletes the account of <see cref="Email"/>, proven by the code that was emailed to it.</summary>
public record DeleteAccountWithCodeRequest(string Email, string Code);
