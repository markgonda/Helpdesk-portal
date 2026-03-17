// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
#nullable disable

using System;
using System.Threading.Tasks;
using PublicTicketSystem.Models;
using PublicTicketSystem.Services.Sms;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace PublicTicketSystem.Areas.Identity.Pages.Account.Manage
{
    public class TwoFactorAuthenticationModel : PageModel
    {
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly SignInManager<ApplicationUser> _signInManager;
        private readonly ILogger<TwoFactorAuthenticationModel> _logger;
        private readonly ISmsSender _smsSender;
        private readonly IWebHostEnvironment _env;
        private readonly TwilioOptions _twilio;

        public TwoFactorAuthenticationModel(
            UserManager<ApplicationUser> userManager,
            SignInManager<ApplicationUser> signInManager,
            ILogger<TwoFactorAuthenticationModel> logger,
            ISmsSender smsSender,
            IWebHostEnvironment env,
            IOptions<TwilioOptions> twilioOptions)
        {
            _userManager = userManager;
            _signInManager = signInManager;
            _logger = logger;
            _smsSender = smsSender;
            _env = env;
            _twilio = twilioOptions.Value;
        }

        /// <summary>
        ///     This API supports the ASP.NET Core Identity default UI infrastructure and is not intended to be used
        ///     directly from your code. This API may change or be removed in future releases.
        /// </summary>
        public bool HasAuthenticator { get; set; }

        /// <summary>
        ///     This API supports the ASP.NET Core Identity default UI infrastructure and is not intended to be used
        ///     directly from your code. This API may change or be removed in future releases.
        /// </summary>
        public int RecoveryCodesLeft { get; set; }

        /// <summary>
        ///     This API supports the ASP.NET Core Identity default UI infrastructure and is not intended to be used
        ///     directly from your code. This API may change or be removed in future releases.
        /// </summary>
        [BindProperty]
        public bool Is2faEnabled { get; set; }

        /// <summary>
        ///     This API supports the ASP.NET Core Identity default UI infrastructure and is not intended to be used
        ///     directly from your code. This API may change or be removed in future releases.
        /// </summary>
        public bool IsMachineRemembered { get; set; }

        public bool HasPhoneNumber { get; set; }

        public bool IsPhoneNumberConfirmed { get; set; }

        [BindProperty]
        [System.ComponentModel.DataAnnotations.Display(Name = "SMS verification code")]
        public string SmsVerificationCode { get; set; } = string.Empty;

        /// <summary>
        ///     This API supports the ASP.NET Core Identity default UI infrastructure and is not intended to be used
        ///     directly from your code. This API may change or be removed in future releases.
        /// </summary>
        [TempData]
        public string StatusMessage { get; set; } = string.Empty;

        public async Task<IActionResult> OnGetAsync()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null)
            {
                return NotFound($"Unable to load user with ID '{_userManager.GetUserId(User)}'.");
            }

            HasAuthenticator = await _userManager.GetAuthenticatorKeyAsync(user) != null;
            Is2faEnabled = await _userManager.GetTwoFactorEnabledAsync(user);
            IsMachineRemembered = await _signInManager.IsTwoFactorClientRememberedAsync(user);
            RecoveryCodesLeft = await _userManager.CountRecoveryCodesAsync(user);

            var phoneNumber = await _userManager.GetPhoneNumberAsync(user);
            HasPhoneNumber = !string.IsNullOrWhiteSpace(phoneNumber);
            IsPhoneNumberConfirmed = user.PhoneNumberConfirmed;

            return Page();
        }

        public async Task<IActionResult> OnPostAsync()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null)
            {
                return NotFound($"Unable to load user with ID '{_userManager.GetUserId(User)}'.");
            }

            await _signInManager.ForgetTwoFactorClientAsync();
            StatusMessage = "The current browser has been forgotten. When you login again from this browser you will be prompted for your 2fa code.";
            return RedirectToPage();
        }

        public async Task<IActionResult> OnPostSendSmsCodeAsync()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null)
            {
                return NotFound($"Unable to load user with ID '{_userManager.GetUserId(User)}'.");
            }

            var phoneNumber = await _userManager.GetPhoneNumberAsync(user);
            if (string.IsNullOrWhiteSpace(phoneNumber))
            {
                StatusMessage = "Please add a phone number on your Profile page first.";
                return RedirectToPage();
            }

            // Require a real SMS provider whenever the user expects a text message.
            // (The previous dev fallback only logged the message, which looked like success but sent nothing.)
            if (!_twilio.IsConfigured)
            {
                StatusMessage = "SMS is not configured yet. To receive texts, set Twilio:AccountSid, Twilio:AuthToken, and Twilio:FromNumber in appsettings (or environment variables).";
                return RedirectToPage();
            }

            // Phone verification flow: generate a code and send via SMS.
            var code = await _userManager.GenerateChangePhoneNumberTokenAsync(user, phoneNumber);

            try
            {
                await _smsSender.SendAsync(phoneNumber, $"Your Help Desk verification code is: {code}");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to send SMS verification code.");
                StatusMessage = "Unable to send SMS right now. Please contact an administrator.";
                return RedirectToPage();
            }

            // Never display the code in the UI.
            StatusMessage = "Verification code sent.";
            return RedirectToPage();
        }

        public async Task<IActionResult> OnPostVerifySmsCodeAsync()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null)
            {
                return NotFound($"Unable to load user with ID '{_userManager.GetUserId(User)}'.");
            }

            var phoneNumber = await _userManager.GetPhoneNumberAsync(user);
            if (string.IsNullOrWhiteSpace(phoneNumber))
            {
                StatusMessage = "Please add a phone number on your Profile page first.";
                return RedirectToPage();
            }

            if (string.IsNullOrWhiteSpace(SmsVerificationCode))
            {
                StatusMessage = "Please enter the SMS verification code.";
                return RedirectToPage();
            }

            // This both verifies the code AND marks the phone number as confirmed.
            var result = await _userManager.ChangePhoneNumberAsync(user, phoneNumber, SmsVerificationCode);
            if (!result.Succeeded)
            {
                StatusMessage = "Invalid SMS verification code. Please try again.";
                return RedirectToPage();
            }

            await _signInManager.RefreshSignInAsync(user);
            StatusMessage = "Phone number verified. You can now use SMS as a 2FA method.";
            return RedirectToPage();
        }

        public async Task<IActionResult> OnPostEnableSms2faAsync()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null)
            {
                return NotFound($"Unable to load user with ID '{_userManager.GetUserId(User)}'.");
            }

            if (!user.PhoneNumberConfirmed)
            {
                StatusMessage = "Please verify your phone number first (send a code and verify it).";
                return RedirectToPage();
            }

            await _userManager.SetTwoFactorEnabledAsync(user, true);
            await _signInManager.RefreshSignInAsync(user);
            StatusMessage = "Two-factor authentication is enabled. You can use an authenticator app or SMS.";
            return RedirectToPage();
        }
    }
}
