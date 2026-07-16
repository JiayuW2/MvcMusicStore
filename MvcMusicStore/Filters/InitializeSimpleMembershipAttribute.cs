using System;
using Microsoft.AspNetCore.Mvc.Filters;

namespace MvcMusicStore.Filters
{
    /// <summary>
    /// This attribute previously initialized ASP.NET SimpleMembership on first request.
    /// In ASP.NET Core, Identity is configured via DI in Program.cs
    /// (AddIdentity / AddEntityFrameworkStores), so per-request initialization is unnecessary.
    /// This class is retained as a no-op so that any existing [InitializeSimpleMembership]
    /// decorators continue to compile.
    /// </summary>
    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = false, Inherited = true)]
    public sealed class InitializeSimpleMembershipAttribute : ActionFilterAttribute
    {
        public override void OnActionExecuting(ActionExecutingContext filterContext)
        {
            // No-op: ASP.NET Core Identity initialization is handled by DI in Program.cs.
            // SimpleMembership and WebSecurity.InitializeDatabaseConnection are no longer needed.
        }
    }
}
