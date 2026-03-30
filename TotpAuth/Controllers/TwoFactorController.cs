using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using TotpAuth.Models;
using TotpAuth.Models.ViewModels;
using TotpAuth.Services;

namespace TotpAuth.Controllers;

public class TwoFactorController : Controller
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly SignInManager<ApplicationUser> _signInManager;
    private readonly ITotpService _totpService;

    public TwoFactorController(
        UserManager<ApplicationUser> userManager,
        SignInManager<ApplicationUser> signInManager,
        ITotpService totpService)
    {
        _userManager = userManager;
        _signInManager = signInManager;
        _totpService = totpService;
    }

    [Authorize]
    [HttpGet]
    public IActionResult Setup()
    {
        var user = _userManager.GetUserAsync(User).Result;
        var setupInfo = _totpService.GenerateSetupInfo(user!.Email!);

        // Store the plaintext secret in TempData for the POST
        TempData["TotpSecret"] = setupInfo.Base32Secret;

        var model = new TotpSetupViewModel
        {
            QrCodeDataUri = setupInfo.QrCodeDataUri,
            ManualEntryKey = setupInfo.Base32Secret
        };

        return View(model);
    }

    [Authorize]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Setup(TotpSetupViewModel model)
    {
        var secret = TempData["TotpSecret"]?.ToString();

        if (string.IsNullOrEmpty(secret))
            return RedirectToAction("Setup");

        if (!ModelState.IsValid)
        {
            // Re-generate QR code since TempData is consumed
            var user2 = await _userManager.GetUserAsync(User);
            var setupInfo = _totpService.GenerateSetupInfo(user2!.Email!);
            model.QrCodeDataUri = setupInfo.QrCodeDataUri;
            model.ManualEntryKey = setupInfo.Base32Secret;
            TempData["TotpSecret"] = setupInfo.Base32Secret;
            return View(model);
        }

        if (!_totpService.VerifyCode(secret, model.Code))
        {
            ModelState.AddModelError("Code", "Invalid code. Please try again.");
            // Re-generate QR with the same secret
            var user3 = await _userManager.GetUserAsync(User);
            var newSetup = _totpService.GenerateSetupInfo(user3!.Email!);
            model.QrCodeDataUri = newSetup.QrCodeDataUri;
            model.ManualEntryKey = newSetup.Base32Secret;
            TempData["TotpSecret"] = newSetup.Base32Secret;
            return View(model);
        }

        // Code verified - encrypt and save the secret
        var user = await _userManager.GetUserAsync(User);
        user!.EncryptedTotpSecret = _totpService.EncryptSecret(secret);
        user.IsTotpEnabled = true;
        await _userManager.UpdateAsync(user);

        TempData["Message"] = "Two-factor authentication has been enabled.";
        return RedirectToAction("Index", "Dashboard");
    }

    // Login 2FA verification - no [Authorize] since user isn't signed in yet
    [HttpGet]
    public IActionResult VerifyCode()
    {
        var userId = HttpContext.Session.GetString("TwoFactorUserId");
        if (string.IsNullOrEmpty(userId))
            return RedirectToAction("Login", "Account");

        return View(new TotpVerifyViewModel());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> VerifyCode(TotpVerifyViewModel model)
    {
        var userId = HttpContext.Session.GetString("TwoFactorUserId");
        if (string.IsNullOrEmpty(userId))
            return RedirectToAction("Login", "Account");

        if (!ModelState.IsValid)
            return View(model);

        var user = await _userManager.FindByIdAsync(userId);
        if (user?.EncryptedTotpSecret == null)
            return RedirectToAction("Login", "Account");

        var secret = _totpService.DecryptSecret(user.EncryptedTotpSecret);

        if (!_totpService.VerifyCode(secret, model.Code))
        {
            ModelState.AddModelError("Code", "Invalid code. Please try again.");
            return View(model);
        }

        // Code is valid - sign in the user
        HttpContext.Session.Remove("TwoFactorUserId");
        await _signInManager.SignInAsync(user, isPersistent: false);
        return RedirectToAction("Index", "Dashboard");
    }

    [Authorize]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Disable()
    {
        var user = await _userManager.GetUserAsync(User);
        user!.EncryptedTotpSecret = null;
        user.IsTotpEnabled = false;
        await _userManager.UpdateAsync(user);

        TempData["Message"] = "Two-factor authentication has been disabled.";
        return RedirectToAction("Index", "Dashboard");
    }
}
