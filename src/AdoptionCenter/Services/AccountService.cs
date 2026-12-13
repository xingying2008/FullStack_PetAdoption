using AdoptionCenter.Data;
using AdoptionCenter.Models;
using Microsoft.AspNetCore.Identity;

namespace AdoptionCenter.Services;

public class AccountService(AdoptionDb db, UserManager<AppUser> users, SignInManager<AppUser> signIn)
{
    public async Task<IdentityResult> Register(RegisterForm input)
    {
        await using var tx = await db.Database.BeginTransactionAsync();
        var email = input.Email.Trim();
        var user = new AppUser { FullName = input.FullName.Trim(), Email = email, UserName = email };
        var result = await users.CreateAsync(user, input.Password);
        if (!result.Succeeded)
            return result;
        result = await users.AddToRoleAsync(user, Roles.Adopter);
        if (!result.Succeeded)
            return result;
        await tx.CommitAsync();
        await signIn.SignInAsync(user, isPersistent: false);
        return result;
    }

    public async Task<bool> Login(LoginForm input)
    {
        var result = await signIn.PasswordSignInAsync(input.Email.Trim(), input.Password, input.RememberMe, lockoutOnFailure: true);
        return result.Succeeded;
    }
}
