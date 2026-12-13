using System.Data;
using AdoptionCenter.Data;
using AdoptionCenter.Models;
using Microsoft.EntityFrameworkCore;

namespace AdoptionCenter.Services;

public class AdoptionService(AdoptionDb db, AccessScope scope)
{
    public IQueryable<AdoptionApplication> Visible => scope.VisibleApplications
        .Include(a => a.Pet).Include(a => a.Organization).Include(a => a.User).Include(a => a.ReviewedBy);
    public static void SameVersion(Guid original, Guid submitted)
    {
        if (original != submitted)
            throw new WorkflowError(409, "This record changed. Reopen it before saving.");
    }
    public async Task<AdoptionApplication> Submit(int petId, ApplicationForm form, string? deskApplicantId = null)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var query = deskApplicantId is null ? db.Pets : scope.Pets;
        var pet = await query.SingleOrDefaultAsync(p => p.PetId == petId) ?? throw Missing();
        if (pet.AdoptionStatus != PetStatus.Available)
            throw new WorkflowError(409, "This pet is no longer accepting applications.");
        var user = deskApplicantId ?? scope.UserId;
        if (await db.Applications.AnyAsync(a => a.PetId == petId && a.UserId == user && a.ApplicationStatus == ApplicationStatus.Pending))
            throw new WorkflowError(409, "An application for this pet is already pending.");
        var app = new AdoptionApplication { PetId = petId, OrgId = pet.OrgId, UserId = user };
        ApplyDetails(app, form);
        db.Applications.Add(app);
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return app;
    }
    public async Task Edit(int id, ApplicationForm form)
    {
        var app = await scope.VisibleApplications.SingleOrDefaultAsync(a => a.ApplicationId == id) ?? throw Missing();
        Pending(app, form.Version);
        ApplyDetails(app, form);
        await db.SaveChangesAsync();
    }
    public async Task Withdraw(int id, Guid version)
    {
        var app = await db.Applications.SingleOrDefaultAsync(a => a.ApplicationId == id && a.UserId == scope.UserId) ?? throw Missing();
        Pending(app, version);
        app.ApplicationStatus = ApplicationStatus.Withdrawn;
        await db.SaveChangesAsync();
    }
    public async Task Decide(int id, DecisionForm input)
    {
        if (input.Decision is not (ApplicationStatus.Approved or ApplicationStatus.Declined))
            throw new WorkflowError(400, "Choose Approve or Decline.");
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var app = await scope.Queue.Include(a => a.Pet).SingleOrDefaultAsync(a => a.ApplicationId == id) ?? throw Missing();
        Pending(app, input.Version);
        if (input.Decision == ApplicationStatus.Approved)
        {
            if (app.Pet.AdoptionStatus == PetStatus.Adopted)
                throw new WorkflowError(409, "This pet already has an approved adoption.");
            app.Pet.AdoptionStatus = PetStatus.Adopted;
            var others = await db.Applications.Where(a => a.PetId == app.PetId && a.ApplicationId != id
                && a.ApplicationStatus == ApplicationStatus.Pending).ToListAsync();
            foreach (var other in others)
            {
                other.ApplicationStatus = ApplicationStatus.Declined;
                other.ReviewedByUserId = scope.UserId;
            }
        }
        app.ApplicationStatus = input.Decision.Value;
        app.ReviewedByUserId = scope.UserId;
        await db.SaveChangesAsync();
        await tx.CommitAsync();
    }
    public async Task Delete(int id, Guid version)
    {
        var app = await scope.Queue.SingleOrDefaultAsync(a => a.ApplicationId == id) ?? throw Missing();
        SameVersion(app.Version, version);
        if (app.ApplicationStatus == ApplicationStatus.Approved)
            throw new WorkflowError(409, "The approved application is the adoption record and must be retained.");
        db.Remove(app);
        await db.SaveChangesAsync();
    }
    private static void Pending(AdoptionApplication app, Guid version)
    {
        SameVersion(app.Version, version);
        if (app.ApplicationStatus != ApplicationStatus.Pending)
            throw new WorkflowError(409, "Only a pending application can be changed.");
    }
    private static void ApplyDetails(AdoptionApplication app, ApplicationForm form)
    {
        app.ContactPhone = form.ContactPhone.Trim();
        app.HousingType = form.HousingType!.Value;
        app.HasPetExperience = form.HasPetExperience;
        app.OtherPetsAtHome = form.OtherPetsAtHome;
        app.Remarks = form.Remarks.Trim();
    }
    public static WorkflowError Missing() => new(404, "The requested record is unavailable.");
}
