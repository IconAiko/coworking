using GatewayService.Services;
using GatewayService.ViewModels;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GatewayService.Controllers;

[AllowAnonymous]
public class AccountController(AccountService accounts) : WebController
{
    [HttpGet]
    public IActionResult Login(string? returnUrl)
    {
        if (User.Identity?.IsAuthenticated == true)
            return RedirectToAction("Index", "Catalog");
        return View(new LoginForm { ReturnUrl = returnUrl });
    }

    [HttpPost]
    public async Task<IActionResult> Login(LoginForm form, CancellationToken ct)
    {
        if (!ModelState.IsValid)
            return View(form);
        var result = await accounts.LoginAsync(form, ct);
        if (result.Error != null)
        {
            ModelState.AddModelError("", result.Error);
            return View(form);
        }
        await AccountService.SignInAsync(HttpContext, result.User!);
        return Url.IsLocalUrl(form.ReturnUrl)
            ? LocalRedirect(form.ReturnUrl!) : RedirectToAction("Index", "Catalog");
    }

    [HttpGet]
    public IActionResult Register() => View(new RegisterRequest());

    [HttpPost]
    public async Task<IActionResult> Register(RegisterRequest form, CancellationToken ct)
    {
        if (!ModelState.IsValid)
            return View(form);
        var result = await accounts.RegisterAsync(form, ct);
        if (result.Error != null)
        {
            ModelState.AddModelError("", result.Error);
            return View(form);
        }
        TempData["Message"] = "Регистрация завершена. Теперь войдите в систему";
        return RedirectToAction(nameof(Login));
    }

    [HttpPost]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return RedirectToAction("Index", "Catalog");
    }

    [HttpGet]
    public IActionResult Denied()
    {
        Response.StatusCode = 403;
        return View("Error", new ErrorViewModel(403, "У вас нет доступа к этой странице"));
    }
}
