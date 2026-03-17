// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
#nullable disable

using System.ComponentModel.DataAnnotations;
using System.Threading.Tasks;
using PublicTicketSystem.Models;
using PublicTicketSystem.Services.Sms;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace PublicTicketSystem.Areas.Identity.Pages.Account
{
    public class LoginWithPhone2faModel : PageModel
    {
        private readonly SignInManager<ApplicationUser> _signInManager;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly ILogger<LoginWithPhone2faModel> _logger;
        private readonly ISmsSender _smsSender;
        private readonly IWebHostEnvironment _env;
        private readonly TwilioOptions _twilio;

        public LoginWithPhone2faModel(
            SignInManager<ApplicationUser> signInManager,
            UserManager<ApplicationUser> userManager,
            ILogger<LoginWithPhone2faModel> logger,
            ISmsSender smsSender,
            IWebHostEnvironment env,
            IOptions<TwilioOptions> twilioOptions)
        {
            _signInManager = signInManager;
            _userManager = userManager;
            _logger = logger;
            _smsSender = smsSender;
            _env = env;
            _twilio = twilioOptions.Value;
        }

        [BindProperty]
        public InputModel Input { get; set; }

        [TempData]
        public string StatusMessage { get; set; }

        [BindProperty(SupportsGet = true)]
        public string ReturnUrl { get; set; }

        [BindProperty(SupportsGet = true)]
        public bool RememberMe { get; set; }

        // Optional override when using a non-Phone provider name
        [BindProperty(SupportsGet = true)]
        public string Provider { get; set; } = "Phone";

        public class InputModel
        {
            [Required]
            [Display(Name = "2FA code")]
            public string TwoFactorCode { get; set; }

            [Display(Name = "Remember this machine")]
            public bool RememberMachine { get; set; }
        }

        public async Task<IActionResult> OnGetAsync()
        {
            var user = await _signInManager.GetTwoFactorAuthenticationUserAsync();
            if (user == null)
            {
                return RedirectToPage("./Login");
            }

            await SendCodeAsync(user);
            return Page();
        }

        public async Task<IActionResult> OnPostAsync()
        {
            var user = await _signInManager.GetTwoFactorAuthenticationUserAsync();
            if (user == null)
            {
                return RedirectToPage("./Login");
            }

            if (!ModelState.IsValid)
            {
                return Page();
            }

            var code = Input.TwoFactorCode.Replace(" ", string.Empty).Replace("-", string.Empty);

            var result = await _signInManager.TwoFactorSignInAsync(Provider, code, RememberMe, Input.RememberMachine);

            if (result.Succeeded)
            {
                _logger.LogInformation("User logged in with 2FA provider {Provider}.", Provider);
                return LocalRedirect(ReturnUrl ?? Url.Content("~/"));
            }

            if (result.IsLockedOut)
            {
                _logger.LogWarning("User account locked out.");
                return RedirectToPage("./Lockout");
            }

            ModelState.AddModelError(string.Empty, "Invalid code.");
            return Page();
        }

        public async Task<IActionResult> OnPostResendAsync()
        {
            var user = await _signInManager.GetTwoFactorAuthenticationUserAsync();
            if (user == null)
            {
                return RedirectToPage("./Login");
            }

            await SendCodeAsync(user);
            return RedirectToPage(new { ReturnUrl, RememberMe, Provider });
        }

        private async Task SendCodeAsync(ApplicationUser user)
        {
            var phoneNumber = await _userManager.GetPhoneNumberAsync(user);
            if (string.IsNullOrWhiteSpace(phoneNumber) || !user.PhoneNumberConfirmed)
            {
                StatusMessage = "No verified phone number is on file. Please verify your phone number in Account Settings.";
                return;
            }

            // In production we require a real SMS provider.
            if (!_env.IsDevelopment() && !_twilio.IsConfigured)
            {
                StatusMessage = "SMS is not configured for this environment. Please contact an administrator.";
                return;
            }

            var token = await _userManager.GenerateTwoFactorTokenAsync(user, Provider);

            try
            {
                await _smsSender.SendAsync(phoneNumber, $"Your Help Desk security code is: {token}");
            }
            catch (System.Exception ex)
            {
                _logger.LogError(ex, "Failed to send SMS 2FA code.");
                StatusMessage = "Unable to send a text message right now. Please try again or use another 2FA method.";
                return;
            }

            StatusMessage = _env.IsDevelopment()
                ? $"Text message sent. (Dev: {token})"
                : "Text message sent.";
        }
    }
}
