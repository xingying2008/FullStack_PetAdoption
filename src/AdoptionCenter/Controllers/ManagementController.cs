using System.Data;
using AdoptionCenter.Data;
using AdoptionCenter.Models;
using AdoptionCenter.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace AdoptionCenter.Controllers;

[Authorize(Roles = Roles.Team), Route("manage")]
public class ManagementController(AdoptionDb db, AccessScope scope, AdoptionService adoptions, UserManager<AppUser> users) : Controller
{
    private IQueryable<QueueRow> Rows => scope.Queue.AsNoTracking().OrderByDescending(a => a.ApplicationDate)
        .Select(a => new QueueRow(a.ApplicationId, a.Pet.PetName, a.User.FullName, a.Organization.OrgName,
            Display.Status(a.ApplicationStatus), a.ApplicationDate));

    [HttpGet("")]
    public async Task<IActionResult> Index() => View(new PortalPage(await scope.Pets.CountAsync(),
        await scope.Queue.CountAsync(a => a.ApplicationStatus == ApplicationStatus.Pending), await scope.Events.CountAsync(),
        await Rows.Take(5).ToListAsync()));

    [HttpGet("applications")]
    public async Task<IActionResult> Applications() => View(await Rows.ToArrayAsync());
    [HttpGet("applications/new")]
    public async Task<IActionResult> NewApplication()
    {
        await PetChoices();
        return View(new DeskApplicationForm());
    }
    [HttpPost("applications/new")]
    public async Task<IActionResult> NewApplication(DeskApplicationForm form)
    {
        if (ModelState.IsValid)
        {
            var user = await users.FindByEmailAsync(form.ApplicantEmail.Trim());
            if (user == null || !await users.IsInRoleAsync(user, Roles.Adopter))
                ModelState.AddModelError(nameof(form.ApplicantEmail), "Enter the email of a registered adopter.");
            else
            {
                var app = await adoptions.Submit(form.PetId, form, user.Id);
                TempData["Notice"] = "Application recorded.";
                return Redirect($"/applications/{app.ApplicationId}");
            }
        }
        await PetChoices();
        return View(form);
    }
    private async Task PetChoices() => ViewBag.Pets = new SelectList(await scope.Pets.AsNoTracking()
        .Where(p => p.AdoptionStatus == PetStatus.Available).OrderBy(p => p.PetName)
        .Select(p => new { p.PetId, Label = p.PetName + " · " + p.Organization.OrgName }).ToListAsync(), "PetId", "Label");

    private async Task OrgChoices() => ViewBag.Organizations = new SelectList(
        await scope.Organizations.AsNoTracking().OrderBy(o => o.OrgName).ToListAsync(), "OrgId", "OrgName");

    [HttpGet("pets")]
    public async Task<IActionResult> Pets() => View(await scope.Pets.AsNoTracking().Include(p => p.Organization).OrderBy(p => p.PetName).ToListAsync());
    [HttpGet("pets/new"), HttpGet("pets/{id:int}/edit")]
    public async Task<IActionResult> Pet([FromRoute] int? id)
    {
        var p = id.HasValue ? await scope.Pets.AsNoTracking().SingleOrDefaultAsync(x => x.PetId == id) : null;
        if (id.HasValue && p is null)
            return NotFound();
        await OrgChoices();
        ViewBag.Id = id;
        return View(p == null ? new PetForm() : new PetForm
        {
            PetName = p.PetName,
            Species = p.Species,
            Breed = p.Breed,
            Gender = p.Gender,
            AgeMonths = p.AgeMonths,
            Colour = p.Colour,
            HdbApproved = p.HdbApproved,
            Description = p.Description,
            ImageUrl = p.ImageUrl,
            OrgId = p.OrgId,
            AdoptionStatus = p.AdoptionStatus,
            Version = p.Version
        });
    }
    [HttpPost("pets/new"), HttpPost("pets/{id:int}/edit")]
    public async Task<IActionResult> Pet([FromRoute] int? id, PetForm form)
    {
        var p = id.HasValue ? await scope.Pets.SingleOrDefaultAsync(x => x.PetId == id) : null;
        if (id.HasValue && p is null)
            return NotFound();
        if (p != null)
        {
            AdoptionService.SameVersion(p.Version, form.Version);
            if (p.OrgId != form.OrgId)
                return BadRequest();
        }
        if (form.OrgId > 0 && !await scope.CanManage(form.OrgId))
            return NotFound();
        if ((p?.AdoptionStatus == PetStatus.Adopted) != (form.AdoptionStatus == PetStatus.Adopted))
            ModelState.AddModelError("AdoptionStatus", "An approved application determines the adopted status.");
        if (!ModelState.IsValid)
        {
            await OrgChoices();
            ViewBag.Id = id;
            return View(form);
        }
        if (p == null)
        {
            p = new Pet { OrgId = form.OrgId, ListedByUserId = scope.UserId };
            db.Pets.Add(p);
        }
        p.PetName = form.PetName.Trim();
        p.Species = form.Species!.Value;
        p.Breed = form.Breed.Trim();
        p.Gender = form.Gender!.Value;
        p.AgeMonths = form.AgeMonths!.Value;
        p.Colour = form.Colour.Trim();
        p.HdbApproved = form.HdbApproved;
        p.Description = form.Description.Trim();
        p.ImageUrl = form.ImageUrl?.Trim();
        p.AdoptionStatus = form.AdoptionStatus;
        await db.SaveChangesAsync();
        TempData["Notice"] = "Pet listing saved.";
        return Redirect("/manage/pets");
    }
    [HttpPost("pets/{id:int}/delete")]
    public async Task<IActionResult> DeletePet(int id, Guid version)
    {
        var pet = await scope.Pets.SingleOrDefaultAsync(p => p.PetId == id);
        if (pet is null)
            return NotFound();
        AdoptionService.SameVersion(pet.Version, version);
        if (await db.Applications.AnyAsync(a => a.PetId == id))
            throw new WorkflowError(409, "This pet has application history and its listing must be retained.");
        db.Pets.Remove(pet);
        await db.SaveChangesAsync();
        TempData["Notice"] = "Listing removed.";
        return Redirect("/manage/pets");
    }
    [HttpGet("organizations")]
    public async Task<IActionResult> Organizations() => View(await scope.Organizations.AsNoTracking().OrderBy(o => o.OrgName).ToListAsync());
    [HttpGet("organizations/new"), HttpGet("organizations/{id:int}/edit")]
    public async Task<IActionResult> Organization([FromRoute] int? id)
    {
        if (!id.HasValue && !scope.IsAdmin)
            return Forbid();
        var o = id.HasValue ? await scope.Organizations.AsNoTracking().SingleOrDefaultAsync(x => x.OrgId == id) : null;
        if (id.HasValue && o is null)
            return NotFound();
        ViewBag.Id = id;
        return View(o == null ? new OrganizationForm() : new OrganizationForm
        {
            OrgName = o.OrgName,
            ContactPerson = o.ContactPerson,
            Email = o.Email,
            PhoneNumber = o.PhoneNumber,
            Address = o.Address,
            Version = o.Version
        });
    }
    [HttpPost("organizations/new"), HttpPost("organizations/{id:int}/edit")]
    public async Task<IActionResult> Organization([FromRoute] int? id, OrganizationForm form)
    {
        if (!id.HasValue && !scope.IsAdmin)
            return Forbid();
        var o = id.HasValue ? await scope.Organizations.SingleOrDefaultAsync(x => x.OrgId == id) : null;
        if (id.HasValue && o is null)
            return NotFound();
        if (o != null)
            AdoptionService.SameVersion(o.Version, form.Version);
        ViewBag.Id = id;
        if (!ModelState.IsValid)
            return View(form);
        if (o == null)
        {
            o = new Organization();
            db.Add(o);
        }
        o.OrgName = form.OrgName.Trim();
        o.ContactPerson = form.ContactPerson.Trim();
        o.Email = form.Email.Trim();
        o.PhoneNumber = form.PhoneNumber.Trim();
        o.Address = form.Address.Trim();
        await db.SaveChangesAsync();
        TempData["Notice"] = "Partner details saved.";
        return Redirect("/manage/organizations");
    }
    [Authorize(Roles = Roles.Admin), HttpPost("organizations/{id:int}/delete")]
    public async Task<IActionResult> DeleteOrganization(int id, Guid version)
    {
        var o = await db.Organizations.FindAsync(id);
        if (o is null)
            return NotFound();
        AdoptionService.SameVersion(o.Version, version);
        if (await db.Pets.AnyAsync(p => p.OrgId == id) || await db.Users.AnyAsync(u => u.OrgId == id) ||
            await db.Events.AnyAsync(e => e.OrgId == id) || await db.Reviews.AnyAsync(r => r.OrgId == id))
            throw new WorkflowError(409, "This partner still has linked pets, staff, events or reviews.");
        db.Remove(o);
        await db.SaveChangesAsync();
        TempData["Notice"] = "Partner removed.";
        return Redirect("/manage/organizations");
    }
    [HttpGet("events")]
    public async Task<IActionResult> Events() => View(await scope.Events.AsNoTracking().Include(e => e.Organization)
        .OrderByDescending(e => e.StartDateTime).ToListAsync());
    [HttpGet("events/new"), HttpGet("events/{id:int}/edit")]
    public async Task<IActionResult> Event([FromRoute] int? id)
    {
        var e = id.HasValue ? await scope.Events.AsNoTracking().SingleOrDefaultAsync(x => x.EventId == id) : null;
        if (id.HasValue && e is null)
            return NotFound();
        await OrgChoices();
        ViewBag.Id = id;
        return View(e == null ? new EventForm() : new EventForm
        {
            EventName = e.EventName,
            EventDescription = e.EventDescription,
            StartDateTime = e.StartDateTime,
            EndDateTime = e.EndDateTime,
            Location = e.Location,
            EventStatus = e.EventStatus,
            OrgId = e.OrgId,
            Version = e.Version
        });
    }
    [HttpPost("events/new"), HttpPost("events/{id:int}/edit")]
    public async Task<IActionResult> Event([FromRoute] int? id, EventForm form)
    {
        var e = id.HasValue ? await scope.Events.SingleOrDefaultAsync(x => x.EventId == id) : null;
        if (id.HasValue && e is null)
            return NotFound();
        if (form.OrgId > 0 && !await scope.CanManage(form.OrgId))
            return NotFound();
        if (e != null)
            AdoptionService.SameVersion(e.Version, form.Version);
        if (!ModelState.IsValid)
        {
            await OrgChoices();
            ViewBag.Id = id;
            return View(form);
        }
        if (e == null)
        {
            e = new OrganizationEvent();
            db.Events.Add(e);
        }
        e.EventName = form.EventName.Trim();
        e.EventDescription = form.EventDescription.Trim();
        e.OrgId = form.OrgId;
        e.StartDateTime = form.StartDateTime!.Value;
        e.EndDateTime = form.EndDateTime!.Value;
        e.Location = form.Location.Trim();
        e.EventStatus = form.EventStatus;
        await db.SaveChangesAsync();
        TempData["Notice"] = "Event saved.";
        return Redirect("/manage/events");
    }
    [HttpPost("events/{id:int}/delete")]
    public async Task<IActionResult> DeleteEvent(int id, Guid version)
    {
        var e = await scope.Events.SingleOrDefaultAsync(x => x.EventId == id);
        if (e is null)
            return NotFound();
        AdoptionService.SameVersion(e.Version, version);
        db.Events.Remove(e);
        await db.SaveChangesAsync();
        TempData["Notice"] = "Event removed.";
        return Redirect("/manage/events");
    }

    [Authorize(Roles = Roles.Admin), HttpGet("users")]
    public async Task<IActionResult> Users()
    {
        var rows = from u in db.Users
                   join ur in db.UserRoles on u.Id equals ur.UserId
                   join role in db.Roles on ur.RoleId equals role.Id
                   orderby u.FullName
                   select new UserRow(u.Id, u.FullName, u.Email!, role.Name!, u.Organization == null ? "—" : u.Organization.OrgName);
        return View(await rows.AsNoTracking().ToListAsync());
    }
    [Authorize(Roles = Roles.Admin), HttpGet("users/{id}/edit")]
    public async Task<IActionResult> UserRole(string id)
    {
        var u = await users.FindByIdAsync(id);
        if (u == null)
            return NotFound();
        ViewBag.Account = u;
        await OrgChoices();
        return View(new RoleForm { Role = (await users.GetRolesAsync(u)).Single(), OrgId = u.OrgId });
    }
    [Authorize(Roles = Roles.Admin), HttpPost("users/{id}/edit")]
    public async Task<IActionResult> UserRole(string id, RoleForm form)
    {
        if (id == scope.UserId)
            throw new WorkflowError(409, "Use a different administrator to change this account's access.");
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var u = await users.FindByIdAsync(id);
        if (u is null)
            return NotFound();
        if (!Roles.All.Contains(form.Role))
            ModelState.AddModelError(nameof(form.Role), "Choose a recognised role.");
        if (form.Role == Roles.Staff && !await db.Organizations.AnyAsync(o => o.OrgId == form.OrgId))
            ModelState.AddModelError(nameof(form.OrgId), "A staff account needs a partner organization.");
        if (!ModelState.IsValid)
        {
            ViewBag.Account = u;
            await OrgChoices();
            return View(form);
        }
        var old = await users.GetRolesAsync(u);
        if (!old.Contains(form.Role))
        {
            Seed.Check(await users.RemoveFromRolesAsync(u, old));
            Seed.Check(await users.AddToRoleAsync(u, form.Role));
        }
        u.OrgId = form.Role == Roles.Staff ? form.OrgId : null;
        Seed.Check(await users.UpdateAsync(u));
        Seed.Check(await users.UpdateSecurityStampAsync(u));
        await tx.CommitAsync();
        TempData["Notice"] = "Account access updated.";
        return Redirect("/manage/users");
    }
}
