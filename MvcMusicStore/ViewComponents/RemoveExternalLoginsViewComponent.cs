using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using MvcMusicStore.Models;

namespace MvcMusicStore.ViewComponents
{
    public class RemoveExternalLoginsViewComponent : ViewComponent
    {
        private readonly UserManager<ApplicationUser> _userManager;

        public RemoveExternalLoginsViewComponent(UserManager<ApplicationUser> userManager)
        {
            _userManager = userManager;
        }

        public async Task<IViewComponentResult> InvokeAsync()
        {
            var user = await _userManager.GetUserAsync(HttpContext.User);
            var logins = await _userManager.GetLoginsAsync(user);
            var externalLogins = new List<ExternalLogin>();
            foreach (var login in logins)
            {
                externalLogins.Add(new ExternalLogin
                {
                    Provider = login.LoginProvider,
                    ProviderDisplayName = login.ProviderDisplayName ?? login.LoginProvider,
                    ProviderUserId = login.ProviderKey,
                });
            }

            ViewBag.ShowRemoveButton = externalLogins.Count > 1 || (user != null && await _userManager.HasPasswordAsync(user));
            return View("_RemoveExternalLoginsPartial", externalLogins);
        }
    }
}
