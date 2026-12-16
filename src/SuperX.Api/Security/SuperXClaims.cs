namespace SuperX.Api.Security;

/// <summary>Claim names in our access tokens: the short JWT names, kept as they are when read.</summary>
public static class SuperXClaims
{
    public const string UserId = "sub";
    public const string Email = "email";
    public const string Name = "name";
    public const string Role = "role";

    /// <summary>The client a customer shops for. Staff tokens have none.</summary>
    public const string ClientId = "client_id";
}
