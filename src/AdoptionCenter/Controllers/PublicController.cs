using AdoptionCenter.Data;
using AdoptionCenter.Models;
using AdoptionCenter.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AdoptionCenter.Controllers;

public class PublicController(AdoptionDb db, AccessScope scope) : Controller
{
    [HttpGet("/")]
    public async Task<IActionResult> Home()
    {
        var available = PetCatalog.Find(db, null, null, false, "Available");
        var hero = await available.OrderByDescending(p => p.PetName == "Buddy").ThenBy(p => p.PetId).FirstOrDefaultAsync();
        var cards = hero is null ? new List<Pet>() : await available.Where(p => p.PetId != hero.PetId).Take(3).ToListAsync();
        return View(new HomePage(hero, cards));
    }
    [HttpGet("/pets"), HttpGet("/pets/cats"), HttpGet("/pets/dogs")]
    public async Task<IActionResult> Pets(string? name, Species? species, bool hdb = false, string status = "Available")
    {
        if (!ModelState.IsValid)
            return BadRequest();
        var path = Request.Path.Value?.ToLowerInvariant();
        species = path switch
        {
            "/pets/cats" => Species.Cat,
            "/pets/dogs" => Species.Dog,
            _ => species
        };
        return View(new BrowsePage(await PetCatalog.Find(db, name, species, hdb, status).ToListAsync(), name, species, hdb, status));
    }
    [HttpGet("/pets/{id:int}")]
    public async Task<IActionResult> Pet(int id)
    {
        var pet = await db.Pets.AsNoTracking().Include(p => p.Organization).SingleOrDefaultAsync(p => p.PetId == id);
        return pet is null ? NotFound() : View(pet);
    }
    [HttpGet("/adoption-guide")]
    public IActionResult Guide() => View();

    [HttpGet("/partners")]
    public async Task<IActionResult> Partners() => View(await db.Organizations.AsNoTracking().OrderBy(o => o.OrgName).ToListAsync());

    [HttpGet("/partners/{id:int}")]
    public async Task<IActionResult> Partner(int id)
    {
        var org = await db.Organizations.AsNoTracking().SingleOrDefaultAsync(o => o.OrgId == id);
        if (org is null)
            return NotFound();
        var pets = await db.Pets.AsNoTracking().Where(p => p.OrgId == id && p.AdoptionStatus == PetStatus.Available).OrderBy(p => p.PetName).ToListAsync();
        var events = await db.Events.AsNoTracking().Where(e => e.OrgId == id).OrderByDescending(e => e.StartDateTime).ToListAsync();
        var reviews = await db.Reviews.AsNoTracking().Include(r => r.User).Where(r => r.OrgId == id).OrderByDescending(r => r.ReviewDate).ToListAsync();
        return View(new PartnerPage(org, pets, events, reviews));
    }

    [Authorize(Roles = Roles.Adopter), HttpGet("/partners/{id:int}/review")]
    public async Task<IActionResult> Review(int id)
    {
        var org = await db.Organizations.FindAsync(id);
        if (org is null)
            return NotFound();
        ViewBag.Org = org;
        var old = await db.Reviews.SingleOrDefaultAsync(r => r.OrgId == id && r.UserId == scope.UserId);
        return View(old == null ? new ReviewForm() : new ReviewForm { Rating = old.Rating, Comment = old.Comment, Version = old.Version });
    }
    [Authorize(Roles = Roles.Adopter), HttpPost("/partners/{id:int}/review")]
    public async Task<IActionResult> Review(int id, ReviewForm form)
    {
        var org = await db.Organizations.FindAsync(id);
        if (org is null)
            return NotFound();
        ViewBag.Org = org;
        if (!ModelState.IsValid)
            return View(form);
        var row = await db.Reviews.SingleOrDefaultAsync(r => r.OrgId == id && r.UserId == scope.UserId);
        if (row == null)
        {
            if (form.Version != Guid.Empty)
                throw AdoptionService.Missing();
            row = new UserReview { OrgId = id, UserId = scope.UserId };
            db.Reviews.Add(row);
        }
        else
            AdoptionService.SameVersion(row.Version, form.Version);
        row.Comment = form.Comment.Trim();
        row.Rating = form.Rating;
        row.ReviewDate = DateTime.UtcNow;
        await db.SaveChangesAsync();
        TempData["Notice"] = "Your review has been saved.";
        return Redirect($"/partners/{id}#reviews");
    }
    [Authorize, HttpPost("/partners/{id:int}/reviews/{reviewId:int}/delete")]
    public async Task<IActionResult> DeleteReview(int id, int reviewId, Guid version)
    {
        var row = await db.Reviews.SingleOrDefaultAsync(r => r.OrgId == id && r.ReviewId == reviewId);
        if (row is null || row.UserId != scope.UserId && !scope.IsAdmin)
            return NotFound();
        AdoptionService.SameVersion(row.Version, version);
        db.Remove(row);
        await db.SaveChangesAsync();
        TempData["Notice"] = "Review removed.";
        return Redirect($"/partners/{id}#reviews");
    }
    [Route("/error"), IgnoreAntiforgeryToken]
    public IActionResult Error()
    {
        Response.StatusCode = 500;
        ViewData["Message"] = "The request could not be completed. Reopen the page and try again.";
        return View("~/Views/Shared/Problem.cshtml");
    }
}
