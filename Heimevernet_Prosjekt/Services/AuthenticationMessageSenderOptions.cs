namespace Heimevernet_Prosjekt.Services;

/// <summary>
/// Where the SendGrid API key is read from (user secrets, never in the code)
/// </summary>
/// <seealso href="https://learn.microsoft.com/aspnet/core/security/authentication/accconfirm">Account confirmation and password recovery</seealso>
public class AuthenticationMessageSenderOptions
{
    public string? SendGridKey { get; set; }
}