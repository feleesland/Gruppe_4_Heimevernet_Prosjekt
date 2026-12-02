using Microsoft.AspNetCore.Authorization.Infrastructure;

namespace Heimevernet_Prosjekt.Security.Authorization
{
    /// <summary>
    /// What the user wants to do with a resource need: read, update or delete.
    /// readonly, so they can't be replaced by mistake somewhere else in the code
    /// </summary>
    /// <seealso href="https://learn.microsoft.com/aspnet/core/security/authorization/resourcebased">Resource-based authorization (Operational requirements)</seealso>
    public static class ResourceNeedOperations
    {
        public static readonly OperationAuthorizationRequirement Read = new() { Name = nameof(Read) };
        public static readonly OperationAuthorizationRequirement Update = new() { Name = nameof(Update) };
        public static readonly OperationAuthorizationRequirement Delete = new() { Name = nameof(Delete) };
    }
}