using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Transactions;
using System.Security.Claims;

using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;

using MvcMusicStore.Filters;
using MvcMusicStore.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;


namespace MvcMusicStore.Controllers
{
    [Authorize]
    [InitializeSimpleMembership]
    public class AccountController : Controller
    {
        //
        // GET: /Account/Login
        [AllowAnonymous]
        public ActionResult Login(string returnUrl)
        {
            ViewBag.ReturnUrl = returnUrl;
            return View();
        }

        //
        // POST: /Account/Login
        [HttpPost]
        [AllowAnonymous]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> Login(LoginModel model, string returnUrl)
        {
            if (ModelState.IsValid && (await HttpContext.RequestServices.GetRequiredService<SignInManager<IdentityUser>>().PasswordSignInAsync(model.UserName, model.Password, model.RememberMe, lockoutOnFailure: false)).Succeeded)
            {
                // Migrate the user's shopping cart
                MigrateShoppingCart(model.UserName);
                return RedirectToLocal(returnUrl);
            }

            // If we got this far, something failed, redisplay form
            ModelState.AddModelError("", "The user name or password provided is incorrect.");
            return View(model);
        }

        private void MigrateShoppingCart(string UserName)
        {
            var storeDb = HttpContext.RequestServices.GetRequiredService<MusicStoreEntities>();
            // Associate shopping cart items with logged-in user
            var cart = ShoppingCart.GetCart(storeDb, this.HttpContext);
            cart.MigrateCart(UserName);
            storeDb.SaveChanges();
            HttpContext.Session.SetString(ShoppingCart.CartSessionKey, UserName);
        }

        //
        // POST: /Account/LogOff
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> LogOff()
        {
            await HttpContext.RequestServices.GetRequiredService<SignInManager<IdentityUser>>().SignOutAsync();
            return RedirectToAction("Index", "Home");
        }

        //
        // GET: /Account/Register
        [AllowAnonymous]
        public ActionResult Register()
        {
            return View();
        }

        //
        // POST: /Account/Register
        [HttpPost]
        [AllowAnonymous]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> Register(RegisterModel model)
        {
            if (ModelState.IsValid)
            {
                // Attempt to register the user
                try
                {
                    var userManager = HttpContext.RequestServices.GetRequiredService<UserManager<IdentityUser>>();
                    var signInManager2 = HttpContext.RequestServices.GetRequiredService<SignInManager<IdentityUser>>();
                    var newUser = new IdentityUser { UserName = model.UserName };
                    var identityResult = await userManager.CreateAsync(newUser, model.Password);
                    if (identityResult.Succeeded)
                    {
                        await signInManager2.SignInAsync(newUser, isPersistent: false);
                        // Migrate the newly registered user's shopping cart
                        MigrateShoppingCart(model.UserName);
                        return RedirectToAction("Index", "Home");
                    }
                }
                catch (Exception e)
                {
                    ModelState.AddModelError("", e.Message);
                }
            }

            // If we got this far, something failed, redisplay form
            return View(model);
        }

        //
        // POST: /Account/Disassociate
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> Disassociate(string provider, string providerUserId)
        {
            var userManager = HttpContext.RequestServices.GetRequiredService<UserManager<IdentityUser>>();
            // Find the user that owns this external login
            var ownerUser = await userManager.FindByLoginAsync(provider, providerUserId);
            string ownerAccount = ownerUser?.UserName;
            ManageMessageId? message = null;
            // Only disassociate the account if the currently logged in user is the owner
            if (ownerAccount == User.Identity.Name)
            {
                var currentUser = await userManager.FindByNameAsync(User.Identity.Name);
                bool hasLocalAccount = await userManager.HasPasswordAsync(currentUser);
                var logins = await userManager.GetLoginsAsync(currentUser);
                if (hasLocalAccount || logins.Count > 1)
                {
                    await userManager.RemoveLoginAsync(currentUser, provider, providerUserId);
                    message = ManageMessageId.RemoveLoginSuccess;
                }
            }

            return RedirectToAction("Manage", new
            {
            Message = message
            }

            );
        }

        //
        // GET: /Account/Manage
        public async Task<ActionResult> Manage(ManageMessageId? message)
        {
            var userManager = HttpContext.RequestServices.GetRequiredService<UserManager<IdentityUser>>();
            var currentUser = await userManager.FindByNameAsync(User.Identity.Name);
            bool hasLocalAccount = currentUser != null && await userManager.HasPasswordAsync(currentUser);
            ViewBag.StatusMessage = message == ManageMessageId.ChangePasswordSuccess ? "Your password has been changed." : message == ManageMessageId.SetPasswordSuccess ? "Your password has been set." : message == ManageMessageId.RemoveLoginSuccess ? "The external login was removed." : "";
            ViewBag.HasLocalPassword = hasLocalAccount;
            ViewBag.ReturnUrl = Url.Action("Manage");
            return View();
        }

        //
        // POST: /Account/Manage
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> Manage(LocalPasswordModel model)
        {
            var userManager = HttpContext.RequestServices.GetRequiredService<UserManager<IdentityUser>>();
            var currentUser = await userManager.FindByNameAsync(User.Identity.Name);
            bool hasLocalAccount = currentUser != null && await userManager.HasPasswordAsync(currentUser);
            ViewBag.HasLocalPassword = hasLocalAccount;
            ViewBag.ReturnUrl = Url.Action("Manage");
            if (hasLocalAccount)
            {
                if (ModelState.IsValid)
                {
                    bool changePasswordSucceeded;
                    try
                    {
                        var result = await userManager.ChangePasswordAsync(currentUser, model.OldPassword, model.NewPassword);
                        changePasswordSucceeded = result.Succeeded;
                    }
                    catch (Exception)
                    {
                        changePasswordSucceeded = false;
                    }

                    if (changePasswordSucceeded)
                    {
                        return RedirectToAction("Manage", new
                        {
                        Message = ManageMessageId.ChangePasswordSuccess
                        }

                        );
                    }
                    else
                    {
                        ModelState.AddModelError("", "The current password is incorrect or the new password is invalid.");
                    }
                }
            }
            else
            {
                // User does not have a local password so remove any validation errors caused by a missing
                // OldPassword field
                ModelStateEntry state = ModelState["OldPassword"];
                if (state != null)
                {
                    state.Errors.Clear();
                }

                if (ModelState.IsValid)
                {
                    try
                    {
                        var result = await userManager.AddPasswordAsync(currentUser, model.NewPassword);
                        if (result.Succeeded)
                        {
                            return RedirectToAction("Manage", new
                            {
                            Message = ManageMessageId.SetPasswordSuccess
                            }

                            );
                        }
                        else
                        {
                            ModelState.AddModelError("", string.Join("; ", result.Errors.Select(e => e.Description)));
                        }
                    }
                    catch (Exception e)
                    {
                        ModelState.AddModelError("", e.Message);
                    }
                }
            }

            // If we got this far, something failed, redisplay form
            return View(model);
        }

        //
        // POST: /Account/ExternalLogin
        [HttpPost]
        [AllowAnonymous]
        [ValidateAntiForgeryToken]
        public ActionResult ExternalLogin(string provider, string returnUrl)
        {
            return new ExternalLoginResult(provider, Url.Action("ExternalLoginCallback", new
            {
            ReturnUrl = returnUrl
            }

            ));
        }

        //
        // GET: /Account/ExternalLoginCallback
        [AllowAnonymous]
        public async Task<ActionResult> ExternalLoginCallback(string returnUrl)
        {
            var signInManager = HttpContext.RequestServices.GetRequiredService<SignInManager<IdentityUser>>();
            var userManager = HttpContext.RequestServices.GetRequiredService<UserManager<IdentityUser>>();

            var info = await signInManager.GetExternalLoginInfoAsync();
            if (info == null)
            {
                return RedirectToAction("ExternalLoginFailure");
            }

            // Sign in the user with the external login provider if the user already has a login
            var signInResult = await signInManager.ExternalLoginSignInAsync(info.LoginProvider, info.ProviderKey, isPersistent: false);
            if (signInResult.Succeeded)
            {
                return RedirectToLocal(returnUrl);
            }

            if (User.Identity.IsAuthenticated)
            {
                // If the current user is logged in, add the new account
                var currentUser = await userManager.FindByNameAsync(User.Identity.Name);
                await userManager.AddLoginAsync(currentUser, info);
                return RedirectToLocal(returnUrl);
            }
            else
            {
                // User is new, ask for their desired membership name
                string loginData = Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes($"{info.LoginProvider}|{info.ProviderKey}"));
                ViewBag.ProviderDisplayName = info.ProviderDisplayName ?? info.LoginProvider;
                ViewBag.ReturnUrl = returnUrl;
                string userName = info.Principal.FindFirstValue(ClaimTypes.Name) ?? info.Principal.FindFirstValue(ClaimTypes.Email) ?? string.Empty;
                return View("ExternalLoginConfirmation", new RegisterExternalLoginModel { UserName = userName, ExternalLoginData = loginData });
            }
        }

        //
        // POST: /Account/ExternalLoginConfirmation
        [HttpPost]
        [AllowAnonymous]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> ExternalLoginConfirmation(RegisterExternalLoginModel model, string returnUrl)
        {
            string provider = null;
            string providerUserId = null;

            if (User.Identity.IsAuthenticated)
            {
                return RedirectToAction("Manage");
            }

            // Deserialize provider info from base64
            try
            {
                string decoded = System.Text.Encoding.UTF8.GetString(Convert.FromBase64String(model.ExternalLoginData ?? string.Empty));
                var parts = decoded.Split('|');
                if (parts.Length != 2)
                    return RedirectToAction("Manage");
                provider = parts[0];
                providerUserId = parts[1];
            }
            catch
            {
                return RedirectToAction("Manage");
            }

            if (ModelState.IsValid)
            {
                var userManager = HttpContext.RequestServices.GetRequiredService<UserManager<IdentityUser>>();
                var signInManager = HttpContext.RequestServices.GetRequiredService<SignInManager<IdentityUser>>();

                var existingUser = await userManager.FindByNameAsync(model.UserName);
                if (existingUser == null)
                {
                    var newUser = new IdentityUser { UserName = model.UserName };
                    var createResult = await userManager.CreateAsync(newUser);
                    if (createResult.Succeeded)
                    {
                        var loginInfo = new UserLoginInfo(provider, providerUserId, provider);
                        await userManager.AddLoginAsync(newUser, loginInfo);
                        await signInManager.SignInAsync(newUser, isPersistent: false);
                        return RedirectToLocal(returnUrl);
                    }
                    else
                    {
                        foreach (var error in createResult.Errors)
                            ModelState.AddModelError("", error.Description);
                    }
                }
                else
                {
                    ModelState.AddModelError("UserName", "User name already exists. Please enter a different user name.");
                }
            }

            ViewBag.ProviderDisplayName = provider;
            ViewBag.ReturnUrl = returnUrl;
            return View(model);
        }

        //
        // GET: /Account/ExternalLoginFailure
        [AllowAnonymous]
        public ActionResult ExternalLoginFailure()
        {
            return View();
        }

        [AllowAnonymous]
        public ActionResult ExternalLoginsList(string returnUrl)
        {
            ViewBag.ReturnUrl = returnUrl;
            // Return empty list; external providers are configured at startup
            return PartialView("_ExternalLoginsListPartial", new List<Microsoft.AspNetCore.Authentication.AuthenticationScheme>());
        }

        public async Task<ActionResult> RemoveExternalLogins()
        {
            var userManager = HttpContext.RequestServices.GetRequiredService<UserManager<IdentityUser>>();
            var currentUser = await userManager.FindByNameAsync(User.Identity.Name);
            var logins = currentUser != null ? await userManager.GetLoginsAsync(currentUser) : new List<UserLoginInfo>();
            List<ExternalLogin> externalLogins = new List<ExternalLogin>();
            foreach (var login in logins)
            {
                externalLogins.Add(new ExternalLogin { Provider = login.LoginProvider, ProviderDisplayName = login.ProviderDisplayName ?? login.LoginProvider, ProviderUserId = login.ProviderKey });
            }

            bool hasLocalAccount = currentUser != null && await userManager.HasPasswordAsync(currentUser);
            ViewBag.ShowRemoveButton = externalLogins.Count > 1 || hasLocalAccount;
            return PartialView("_RemoveExternalLoginsPartial", externalLogins);
        }

#region Helpers
        private ActionResult RedirectToLocal(string returnUrl)
        {
            if (Url.IsLocalUrl(returnUrl))
            {
                return Redirect(returnUrl);
            }
            else
            {
                return RedirectToAction("Index", "Home");
            }
        }

        public enum ManageMessageId
        {
            ChangePasswordSuccess,
            SetPasswordSuccess,
            RemoveLoginSuccess,
        }

        internal class ExternalLoginResult : ActionResult
        {
            public ExternalLoginResult(string provider, string returnUrl)
            {
                Provider = provider;
                ReturnUrl = returnUrl;
            }

            public string Provider { get; private set; }

            public string ReturnUrl { get; private set; }

            public override async Task ExecuteResultAsync(ActionContext context)
            {
                await context.HttpContext.ChallengeAsync(Provider, new AuthenticationProperties { RedirectUri = ReturnUrl });
            }
        }

        private enum MembershipCreateStatus
        {
            DuplicateUserName,
            DuplicateEmail,
            InvalidPassword,
            InvalidEmail,
            InvalidAnswer,
            InvalidQuestion,
            InvalidUserName,
            ProviderError,
            UserRejected,
        }

        private static string ErrorCodeToString(MembershipCreateStatus createStatus)
        {
            // See http://go.microsoft.com/fwlink/?LinkID=177550 for
            // a full list of status codes.
            switch (createStatus)
            {
                case MembershipCreateStatus.DuplicateUserName:
                    return "User name already exists. Please enter a different user name.";
                case MembershipCreateStatus.DuplicateEmail:
                    return "A user name for that e-mail address already exists. Please enter a different e-mail address.";
                case MembershipCreateStatus.InvalidPassword:
                    return "The password provided is invalid. Please enter a valid password value.";
                case MembershipCreateStatus.InvalidEmail:
                    return "The e-mail address provided is invalid. Please check the value and try again.";
                case MembershipCreateStatus.InvalidAnswer:
                    return "The password retrieval answer provided is invalid. Please check the value and try again.";
                case MembershipCreateStatus.InvalidQuestion:
                    return "The password retrieval question provided is invalid. Please check the value and try again.";
                case MembershipCreateStatus.InvalidUserName:
                    return "The user name provided is invalid. Please check the value and try again.";
                case MembershipCreateStatus.ProviderError:
                    return "The authentication provider returned an error. Please verify your entry and try again. If the problem persists, please contact your system administrator.";
                case MembershipCreateStatus.UserRejected:
                    return "The user creation request has been canceled. Please verify your entry and try again. If the problem persists, please contact your system administrator.";
                default:
                    return "An unknown error occurred. Please verify your entry and try again. If the problem persists, please contact your system administrator.";
            }
        }
#endregion
    }
}
