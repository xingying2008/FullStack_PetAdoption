using System.Security.Claims;
using AdoptionCenter.Data;
using AdoptionCenter.Models;
using Microsoft.EntityFrameworkCore;

namespace AdoptionCenter.Services;

public class AccessScope(AdoptionDb db, IHttpContextAccessor accessor)
{
    private ClaimsPrincipal Principal => accessor.HttpContext!.User;
    public string UserId => Principal.FindFirstValue(ClaimTypes.NameIdentifier) ?? "";
    public bool IsAdmin => Principal.IsInRole(Roles.Admin);
    public bool IsTeam => IsAdmin || Principal.IsInRole(Roles.Staff);
    public IQueryable<Organization> Organizations => IsAdmin ? db.Organizations :
        db.Organizations.Where(o => db.Users.Any(u => u.Id == UserId && u.OrgId == o.OrgId) && IsTeam);
    public IQueryable<Pet> Pets => db.Pets.Where(p => Organizations.Select(o => o.OrgId).Contains(p.OrgId));
    public IQueryable<OrganizationEvent> Events => db.Events.Where(e => Organizations.Select(o => o.OrgId).Contains(e.OrgId));
    public IQueryable<AdoptionApplication> Queue => db.Applications.Where(a => Organizations.Select(o => o.OrgId).Contains(a.OrgId));
    public IQueryable<AdoptionApplication> VisibleApplications => db.Applications.Where(a =>
        a.UserId == UserId || Queue.Select(q => q.ApplicationId).Contains(a.ApplicationId));
    public Task<bool> CanManage(int org) => Organizations.AnyAsync(o => o.OrgId == org);
}
