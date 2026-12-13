using AdoptionCenter.Data;
using AdoptionCenter.Models;
using AdoptionCenter.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AdoptionCenter.Controllers;

[Authorize]
public class ApplicationsController(AdoptionDb db, AdoptionService adoptions, AccessScope scope) : Controller
{
    [HttpGet("/applications")]
    public async Task<IActionResult> Index() => View(await adoptions.Visible.AsNoTracking()
        .Where(a => a.UserId == scope.UserId).OrderByDescending(a => a.ApplicationDate).ToListAsync());
    [HttpGet("/applications/{id:int}")]
    public async Task<IActionResult> Detail(int id)
    {
        var app = await adoptions.Visible.AsNoTracking().SingleOrDefaultAsync(a => a.ApplicationId == id);
        if (app is null)
            return NotFound();
        ViewBag.CanReview = await scope.CanManage(app.OrgId);
        return View(app);
    }
    [HttpGet("/pets/{id:int}/apply")]
    public async Task<IActionResult> Apply(int id)
    {
        var pet = await db.Pets.Include(p => p.Organization).SingleOrDefaultAsync(p => p.PetId == id);
        if (pet is null)
            return NotFound();
        if (pet.AdoptionStatus != PetStatus.Available)
            throw new WorkflowError(409, "This pet is no longer accepting applications.");
        var existing = await db.Applications.Where(a => a.PetId == id && a.UserId == scope.UserId && a.ApplicationStatus == ApplicationStatus.Pending)
            .Select(a => (int?)a.ApplicationId).SingleOrDefaultAsync();
        if (existing.HasValue)
            return Redirect($"/applications/{existing}");
        var user = await db.Users.SingleAsync(u => u.Id == scope.UserId);
        ViewBag.Pet = pet;
        ViewBag.Applicant = user.FullName;
        return View("Form", new ApplicationForm { ContactPhone = user.PhoneNumber ?? "" });
    }
    [HttpPost("/pets/{id:int}/apply")]
    public async Task<IActionResult> Apply(int id, ApplicationForm form)
    {
        if (!ModelState.IsValid)
        {
            var pet = await db.Pets.Include(p => p.Organization).SingleOrDefaultAsync(p => p.PetId == id);
            if (pet is null)
                return NotFound();
            ViewBag.Pet = pet;
            ViewBag.Applicant = await db.Users.Where(u => u.Id == scope.UserId).Select(u => u.FullName).SingleAsync();
            return View("Form", form);
        }
        var app = await adoptions.Submit(id, form);
        TempData["Notice"] = "Application submitted. You can follow its status here.";
        return Redirect($"/applications/{app.ApplicationId}");
    }
    [HttpGet("/applications/{id:int}/edit")]
    public async Task<IActionResult> Edit(int id)
    {
        var a = await adoptions.Visible.AsNoTracking().SingleOrDefaultAsync(x => x.ApplicationId == id);
        if (a is null)
            return NotFound();
        if (a.ApplicationStatus != ApplicationStatus.Pending)
            throw new WorkflowError(409, "Only pending applications can be edited.");
        ViewBag.Pet = a.Pet;
        ViewBag.Applicant = a.User.FullName;
        ViewBag.EditId = id;
        return View("Form", new ApplicationForm
        {
            HousingType = a.HousingType,
            ContactPhone = a.ContactPhone,
            HasPetExperience = a.HasPetExperience,
            OtherPetsAtHome = a.OtherPetsAtHome,
            Remarks = a.Remarks,
            Version = a.Version
        });
    }
    [HttpPost("/applications/{id:int}/edit")]
    public async Task<IActionResult> Edit(int id, ApplicationForm form)
    {
        if (!ModelState.IsValid)
        {
            var a = await adoptions.Visible.AsNoTracking().SingleOrDefaultAsync(x => x.ApplicationId == id);
            if (a is null)
                return NotFound();
            ViewBag.Pet = a.Pet;
            ViewBag.Applicant = a.User.FullName;
            ViewBag.EditId = id;
            return View("Form", form);
        }
        await adoptions.Edit(id, form);
        TempData["Notice"] = "Application updated.";
        return Redirect($"/applications/{id}");
    }
    [HttpPost("/applications/{id:int}/withdraw")]
    public async Task<IActionResult> Withdraw(int id, Guid version)
    {
        await adoptions.Withdraw(id, version);
        TempData["Notice"] = "Application withdrawn.";
        return Redirect($"/applications/{id}");
    }
    [Authorize(Roles = Roles.Team), HttpPost("/manage/applications/{id:int}/decision")]
    public async Task<IActionResult> Decide(int id, DecisionForm form)
    {
        if (!ModelState.IsValid)
            return BadRequest();
        await adoptions.Decide(id, form);
        TempData["Notice"] = "Decision saved.";
        return Redirect($"/applications/{id}");
    }
    [Authorize(Roles = Roles.Team), HttpPost("/manage/applications/{id:int}/delete")]
    public async Task<IActionResult> Delete(int id, Guid version)
    {
        await adoptions.Delete(id, version);
        TempData["Notice"] = "Application removed.";
        return Redirect("/manage/applications");
    }
}
