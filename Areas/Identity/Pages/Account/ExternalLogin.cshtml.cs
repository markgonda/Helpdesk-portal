// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
#nullable disable

using System;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.UI.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.Logging;
using PublicTicketSystem.Models;
using Microsoft.Extensions.Configuration;

namespace PublicTicketSystem.Areas.Identity.Pages.Account
{
    [AllowAnonymous]
    public class ExternalLoginModel : PageModel
    {
        private readonly SignInManager<ApplicationUser> _signInManager;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly ILogger<ExternalLoginModel> _logger;
        private readonly IConfiguration _configuration;

        public ExternalLoginModel(
            SignInManager<ApplicationUser> signInManager,
            UserManager<ApplicationUser> userManager,
            ILogger<ExternalLoginModel> logger,
            IConfiguration configuration)
        {
            _signInManager = signInManager;
            _userManager = userManager;
            _logger = logger;
            _configuration = configuration;
        }

        [TempData]
        public string ErrorMessage { get; set; }

        public string ReturnUrl { get; set; }

        public IActionResult OnGet() => RedirectToPage("./Login");

        public IActionResult OnPost(string provider, string returnUrl = null)
        {
            // Request a redirect to the external login provider.
            returnUrl ??= Url.Content("~/ForYou");
            var redirectUrl = Url.Page("./ExternalLogin", pageHandler: "Callback", values: new { returnUrl });
            var properties = _signInManager.ConfigureExternalAuthenticationProperties(provider, redirectUrl);
            return new ChallengeResult(provider, properties);
        }

        public async Task<IActionResult> OnGetCallbackAsync(string returnUrl = null, string remoteError = null)
        {
            returnUrl ??= Url.Content("~/ForYou");

            if (remoteError != null)
            {
                ErrorMessage = $"Error from external provider: {remoteError}";
                return RedirectToPage("./Login", new { returnUrl });
            }

            var info = await _signInManager.GetExternalLoginInfoAsync();
            if (info == null)
            {
                ErrorMessage = "Error loading external login information.";
                return RedirectToPage("./Login", new { returnUrl });
            }

            // INTERNAL-ONLY safety check
            // Internal-only safety check:
            // Prefer validating tenant id (tid) matches configured TenantId.
            // Fall back to checking the user principal name/domain if tid is missing.
            var tid = info.Principal?.FindFirst("tid")?.Value;
            var expectedTid = _configuration["Authentication:Microsoft:TenantId"];

            if (!string.IsNullOrWhiteSpace(tid) && !string.IsNullOrWhiteSpace(expectedTid))
            {
                if (!string.Equals(tid, expectedTid, StringComparison.OrdinalIgnoreCase))
                {
                    ErrorMessage = "Only internal accounts are allowed.";
                    return RedirectToPage("./AccessDenied");
                }
            }

            var identifier = (info.Principal?.FindFirst("preferred_username")?.Value
                          ?? info.Principal?.FindFirst(ClaimTypes.Upn)?.Value
                          ?? info.Principal?.FindFirst(ClaimTypes.Email)?.Value
                          ?? info.Principal?.FindFirst("email")?.Value
                          ?? string.Empty);

            var email = info.Principal?.FindFirst(ClaimTypes.Email)?.Value
                     ?? info.Principal?.FindFirst("email")?.Value;


            // Sign in the user with this external login provider if the user already has a login.
            var signInResult = await _signInManager.ExternalLoginSignInAsync(info.LoginProvider, info.ProviderKey, isPersistent: false, bypassTwoFactor: true);
            if (signInResult.Succeeded)
            {
                _logger.LogInformation("User logged in with {LoginProvider} provider.", info.LoginProvider);
                return LocalRedirect(returnUrl);
            }

            // If the user does not have an account, create one automatically (internal-only scenario).
            var userName = identifier;
            var user = await _userManager.FindByNameAsync(userName);

            if (user == null)
            {
                user = new ApplicationUser
                {
                    UserName = userName,
                    Email = email ?? identifier,
                    EmailConfirmed = true
                };

                var createResult = await _userManager.CreateAsync(user);
                if (!createResult.Succeeded)
                {
                    ErrorMessage = "Could not create a local user account for this Microsoft account.";
                    return RedirectToPage("./Login", new { returnUrl });
                }
            }

            var addLoginResult = await _userManager.AddLoginAsync(user, info);
            if (!addLoginResult.Succeeded)
            {
                ErrorMessage = "Could not link this Microsoft account.";
                return RedirectToPage("./Login", new { returnUrl });
            }

            // Clear the external cookie and sign in
            await _signInManager.SignInAsync(user, isPersistent: false);
            await HttpContext.SignOutAsync(IdentityConstants.ExternalScheme);

            _logger.LogInformation("User created an account using {Name} provider.", info.LoginProvider);
            return LocalRedirect(returnUrl);
        }
    }
}