namespace Heimevernet_Prosjekt.Security.Authorization
{
    /// <summary>
    /// The role names used in [Authorize(Roles = ...)] and IsInRole, so they are only written in one place.
    /// DisplayName is the Norwegian name shown on the pages
    /// </summary>
    /// <seealso href="https://learn.microsoft.com/aspnet/core/security/authorization/roles">Role-based authorization</seealso>
    public static class RoleNames
    {
        public const string Admin = "admin";
        public const string Operator = "operator";
        public const string User = "user";
        public const string Partner = "partner";

        public static string DisplayName(string role) => role switch
        {
            Admin => "Admin",
            Operator => "Operatør",
            User => "Bruker",
            Partner => "Partner",
            _ => role
        };
    }
}