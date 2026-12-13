using AdoptionCenter.Data;
using AdoptionCenter.Models;
using Microsoft.EntityFrameworkCore;

namespace AdoptionCenter.Services;

public static class PetCatalog
{
    public static IQueryable<Pet> Find(AdoptionDb db, string? name, Species? species, bool hdb, string status)
    {
        var query = db.Pets.AsNoTracking().Include(p => p.Organization).AsQueryable();
        if (!string.Equals(status, "all", StringComparison.OrdinalIgnoreCase))
        {
            if (!Enum.TryParse<PetStatus>(status, true, out var value) || !Enum.IsDefined(value))
                throw new WorkflowError(400, "Choose a valid listing status.");
            query = query.Where(p => p.AdoptionStatus == value);
        }
        if (species.HasValue)
            query = query.Where(p => p.Species == species);
        if (hdb)
            query = query.Where(p => p.HdbApproved);
        if (!string.IsNullOrWhiteSpace(name))
        {
            string term = name.Trim().ToLowerInvariant();
            query = query.Where(p => p.PetName.ToLower().Contains(term));
        }
        return query.OrderBy(p => p.PetId);
    }
}
