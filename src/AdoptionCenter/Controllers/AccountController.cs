using AdoptionCenter.Models;
using AdoptionCenter.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace AdoptionCenter.Controllers;

[Route("account")]
public class AccountController(AccountService accounts, UserManager<AppUser> users, SignInManager<AppUser> signIn) : Controller
{
    [HttpGet("register")]
    public IActionResult Register(string? returnUrl) => View(new RegisterForm { ReturnUrl = returnUrl });
    [HttpPost("register")]
    public async Task<IActionResult> Register(RegisterForm form)
    {
        if (!ModelState.IsValid)
            return View(form);
        var result = await accounts.Register(form);
        if (result.Succeeded)
            return LocalRedirect(Url.IsLocalUrl(form.ReturnUrl) ? form.ReturnUrl! : "/pets");
        foreach (var error in result.Errors)
            ModelState.AddModelError("", error.Description);
        return View(form);
    }
    [HttpGet("login")]
    public IActionResult Login(string? returnUrl) => View(new LoginForm { ReturnUrl = returnUrl });
    [HttpPost("login")]
    public async Task<IActionResult> Login(LoginForm form)
    {
        if (ModelState.IsValid && await accounts.Login(form))
            return LocalRedirect(Url.IsLocalUrl(form.ReturnUrl) ? form.ReturnUrl! : "/pets");
        if (ModelState.IsValid)
            ModelState.AddModelError("", "We could not sign you in. Check your email and password or try again later.");
        return View(form);
    }
    [Authorize, HttpPost("logout")]
    public async Task<IActionResult> Logout()
    {
        await signIn.SignOutAsync();
        TempData["Notice"] = "You have logged out.";
        return Redirect("/");
    }
    [Authorize, HttpGet("profile")]
    public async Task<IActionResult> Profile()
    {
        var u = await users.GetUserAsync(User);
        return u is null ? Challenge() : View(new ProfileForm { FullName = u.FullName, Address = u.Address, PhoneNumber = u.PhoneNumber });
    }
    [Authorize, HttpPost("profile")]
    public async Task<IActionResult> Profile(ProfileForm form)
    {
        var u = await users.GetUserAsync(User);
        if (u is null)
            return Challenge();
        if (!ModelState.IsValid)
            return View(form);
        u.FullName = form.FullName.Trim();
        u.PhoneNumber = form.PhoneNumber?.Trim();
        u.Address = form.Address?.Trim();
        var result = await users.UpdateAsync(u);
        if (!result.Succeeded)
        {
            foreach (var e in result.Errors)
                ModelState.AddModelError("", e.Description);
            return View(form);
        }
        TempData["Notice"] = "Profile updated.";
        return Redirect("/account/profile");
    }
    [HttpGet("denied")]
    public IActionResult Denied()
    {
        Response.StatusCode = 403;
        ViewData["Message"] = "This page requires a different account role.";
        return View("~/Views/Shared/Problem.cshtml");
    }
}
