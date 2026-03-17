// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
#nullable disable

using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using PublicTicketSystem.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace PublicTicketSystem.Areas.Identity.Pages.Account
{
    public class Select2faProviderModel : PageModel
    {
        private readonly SignInManager<ApplicationUser> _signInManager;
        private readonly UserManager<ApplicationUser> _userManager;

        public Select2faProviderModel(SignInManager<ApplicationUser> signInManager, UserManager<ApplicationUser> userManager)
        {
            _signInManager = signInManager;
            _userManager = userManager;
        }

        public List<SelectListItem> Providers { get; set; } = new();

        [BindProperty]
        public string SelectedProvider { get; set; }

        [TempData]
        public string StatusMessage { get; set; }

        [BindProperty(SupportsGet = true)]
        public string ReturnUrl { get; set; }

        [BindProperty(SupportsGet = true)]
        public bool RememberMe { get; set; }

        public async Task<IActionResult> OnGetAsync()
        {
            var user = await _signInManager.GetTwoFactorAuthenticationUserAsync();
            if (user == null)
            {
                return RedirectToPage("./Login");
            }

            var providers = await _userManager.GetValidTwoFactorProvidersAsync(user);

            // Prefer Authenticator first if available.
            Providers = providers
                .OrderBy(p => p != "Authenticator")
                .Select(p => new SelectListItem(p, p))
                .ToList();

            SelectedProvider = Providers.FirstOrDefault()?.Value;
            return Page();
        }

        public async Task<IActionResult> OnPostAsync()
        {
            var user = await _signInManager.GetTwoFactorAuthenticationUserAsync();
            if (user == null)
            {
                return RedirectToPage("./Login");
            }

            if (string.IsNullOrWhiteSpace(SelectedProvider))
            {
                StatusMessage = "Please select a 2FA method.";
                return await OnGetAsync();
            }

            if (SelectedProvider == "Authenticator")
            {
                return RedirectToPage("./LoginWith2fa", new { ReturnUrl = ReturnUrl, RememberMe = RememberMe });
            }

            if (SelectedProvider == "Phone")
            {
                return RedirectToPage("./LoginWithPhone2fa", new { ReturnUrl = ReturnUrl, RememberMe = RememberMe });
            }

            // Fallback: treat any other provider as SMS-like.
            return RedirectToPage("./LoginWithPhone2fa", new { ReturnUrl = ReturnUrl, RememberMe = RememberMe, Provider = SelectedProvider });
        }
    }
}
