namespace Heimevernet_Prosjekt.Models;

/// <summary>
/// The error page (Views/Shared/Error.cshtml), from the ASP.NET Core MVC template
/// </summary>
public class ErrorViewModel
{
    public string? RequestId { get; init; }

    public bool ShowRequestId => !string.IsNullOrEmpty(RequestId);
}