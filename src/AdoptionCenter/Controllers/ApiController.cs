using AdoptionCenter.Data;
using AdoptionCenter.Models;
using AdoptionCenter.Services;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AdoptionCenter.Controllers;

[ApiController, Route("api")]
public class AdoptionApiController(AdoptionDb db, AccountService accounts, SignInManager<AppUser> signIn,
    AdoptionService adoptions, AccessScope scope) : ControllerBase
{
    [HttpGet("antiforgery"), ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public object Token([FromServices] IAntiforgery antiforgery) =>
        new
        {
            token = antiforgery.GetAndStoreTokens(HttpContext).RequestToken
        };

    [HttpPost("auth/register")]
    public async Task<IActionResult> Register(RegisterForm form)
    {
        var result = await accounts.Register(form);
        return result.Succeeded ? StatusCode(201, new
        {
            email = form.Email.Trim()
        })
            : BadRequest(new
            {
                errors = result.Errors.Select(e => e.Description)
            });
    }
    [HttpPost("auth/login")]
    public async Task<IActionResult> Login(LoginForm form) =>
        await accounts.Login(form) ? NoContent() : Unauthorized();
    [Authorize, HttpPost("auth/logout")]
    public async Task<IActionResult> Logout()
    {
        await signIn.SignOutAsync();
        return NoContent();
    }

    [HttpGet("pets")]
    public async Task<IActionResult> Pets(string? name, Species? species, bool hdb = false, string status = "Available") =>
        Ok(await PetCatalog.Find(db, name, species, hdb, status).Select(p => new
        {
            p.PetId,
            p.PetName,
            p.Species,
            p.Breed,
            p.AgeMonths,
            p.Gender,
            p.HdbApproved,
            p.AdoptionStatus,
            p.ImageUrl,
            p.OrgId,
            organization = p.Organization.OrgName
        }).ToListAsync());
    [HttpGet("pets/{id:int}")]
    public async Task<IActionResult> Pet(int id)
    {
        var pet = await db.Pets.AsNoTracking().Where(p => p.PetId == id).Select(p => new
        {
            p.PetId,
            p.PetName,
            p.Species,
            p.Breed,
            p.AgeMonths,
            p.Gender,
            p.HdbApproved,
            p.AdoptionStatus,
            p.Colour,
            p.Description,
            p.ImageUrl,
            p.OrgId,
            organization = p.Organization.OrgName
        }).SingleOrDefaultAsync();
        return pet == null ? NotFound() : Ok(pet);
    }
    [Authorize, HttpPost("applications")]
    public async Task<IActionResult> Create(NewApplicationForm form)
    {
        var a = await adoptions.Submit(form.PetId, form);
        return CreatedAtAction(nameof(Application), new
        {
            id = a.ApplicationId
        }, new
        {
            a.ApplicationId,
            a.ApplicationStatus,
            a.Version
        });
    }
    [Authorize, HttpGet("applications/me")]
    public async Task<IActionResult> Mine() => Ok(await db.Applications.AsNoTracking().Where(a => a.UserId == scope.UserId)
        .OrderByDescending(a => a.ApplicationDate).Select(a => new
        {
            a.ApplicationId,
            a.PetId,
            a.Pet.PetName,
            a.ApplicationStatus,
            a.ApplicationDate,
            a.Version
        }).ToListAsync());
    [Authorize, HttpGet("applications/{id:int}")]
    public async Task<IActionResult> Application(int id)
    {
        var row = await scope.VisibleApplications.AsNoTracking().Where(a => a.ApplicationId == id).Select(a => new
        {
            a.ApplicationId,
            a.PetId,
            a.Pet.PetName,
            a.OrgId,
            a.ApplicationStatus,
            a.ApplicationDate,
            a.HousingType,
            a.OtherPetsAtHome,
            a.HasPetExperience,
            a.ContactPhone,
            a.Remarks,
            a.Version
        }).SingleOrDefaultAsync();
        return row == null ? NotFound() : Ok(row);
    }
    [Authorize, HttpPut("applications/{id:int}")]
    public async Task<IActionResult> Edit(int id, ApplicationForm form)
    {
        await adoptions.Edit(id, form);
        return NoContent();
    }
    [Authorize, HttpPost("applications/{id:int}/withdraw")]
    public async Task<IActionResult> Withdraw(int id, VersionInput form)
    {
        await adoptions.Withdraw(id, form.Version);
        return NoContent();
    }
    [Authorize(Roles = Roles.Team), HttpPatch("applications/{id:int}/status")]
    public async Task<IActionResult> UpdateStatus(int id, DecisionForm form)
    {
        await adoptions.Decide(id, form);
        return NoContent();
    }
    [Authorize(Roles = Roles.Team), HttpDelete("applications/{id:int}")]
    public async Task<IActionResult> Delete(int id, [FromQuery] Guid version)
    {
        await adoptions.Delete(id, version);
        return NoContent();
    }
}
public record VersionInput(Guid Version);
