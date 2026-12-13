using System.Security.Cryptography;
using AdoptionCenter.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace AdoptionCenter.Data;

public static class Seed
{
    public static async Task InitializeAsync(IServiceProvider services, bool development, string dataDir)
    {
        var db = services.GetRequiredService<AdoptionDb>();
        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
        var roles = services.GetRequiredService<RoleManager<IdentityRole>>();
        var users = services.GetRequiredService<UserManager<AppUser>>();
        foreach (var role in Roles.All)
            if (!await roles.RoleExistsAsync(role))
                Check(await roles.CreateAsync(new IdentityRole(role)));
        if (!development || await db.Organizations.AnyAsync() || await db.Users.AnyAsync())
        {
            await tx.CommitAsync();
            return;
        }
        var north = new Organization
        {
            OrgName = "Northside Animal Friends",
            ContactPerson = "Mei Tan",
            Email = "north@adoption.test",
            Address = "Bishan, Singapore",
            PhoneNumber = "60000001"
        };
        var east = new Organization
        {
            OrgName = "East Coast Foster Circle",
            ContactPerson = "Ari Lim",
            Email = "east@adoption.test",
            Address = "Tampines, Singapore",
            PhoneNumber = "60000002"
        };
        db.AddRange(north, east);
        await db.SaveChangesAsync();
        // Generated for this local database only. The file lives outside the public web root.
        string password = "Cc!" + Convert.ToHexString(RandomNumberGenerator.GetBytes(10)) + "x7";
        async Task<AppUser> AddUser(string email, string name, string role, int? org = null)
        {
            var user = new AppUser { Email = email, UserName = email, FullName = name, EmailConfirmed = true, OrgId = org };
            Check(await users.CreateAsync(user, password));
            Check(await users.AddToRoleAsync(user, role));
            return user;
        }
        await AddUser("admin@adoption.test", "Alex Ng", Roles.Admin);
        var staff = await AddUser("staff@adoption.test", "Mei Tan", Roles.Staff, north.OrgId);
        var partner = await AddUser("east@adoption.test", "Ari Lim", Roles.Staff, east.OrgId);
        await AddUser("adopter@adoption.test", "Sam Lee", Roles.Adopter);
        Pet Listing(string name, Species species, string breed, Gender gender, int age, string colour,
            bool hdb, string story, AppUser listedBy) => new()
            {
                PetName = name,
                Species = species,
                Breed = breed,
                Gender = gender,
                AgeMonths = age,
                Colour = colour,
                HdbApproved = hdb,
                Description = story,
                Organization = listedBy == staff ? north : east,
                ListedBy = listedBy,
                ImageUrl = "/images/" + name.ToLowerInvariant() + ".webp"
            };
        db.Pets.AddRange(
            Listing("Buddy", Species.Dog, "Golden Retriever", Gender.Male, 36, "Cream", false,
                "Buddy greets familiar faces with his whole body. He likes slow sniffing walks and will carry a soft toy around the house if someone is there to admire it.", staff),
            Listing("Miso", Species.Cat, "Domestic Shorthair", Gender.Female, 24, "Ginger tabby", true,
                "A sunny windowsill and someone reading nearby are Miso’s idea of a good afternoon. Give her a little time and she will settle beside you.", partner),
            Listing("Pip", Species.Dog, "Mixed breed", Gender.Male, 5, "Black and white", false,
                "Pip is learning where his long legs go. He enjoys short training games and would thrive with someone who has time for a puppy’s routine.", staff),
            Listing("Olive", Species.Cat, "Domestic Shorthair", Gender.Female, 48, "Brown tabby", true,
                "Olive watches the room before joining in. A quiet home, a tall scratching post and a gentle introduction will help her settle.", staff),
            Listing("Yuki", Species.Dog, "Spitz mix", Gender.Female, 30, "White", false,
                "Yuki is happiest on a morning walk. She likes a predictable routine and a shady place to nap after exploring with her people.", partner),
            Listing("Pearl", Species.Cat, "Domestic Shorthair", Gender.Female, 4, "Cream", true,
                "Pearl pounces on paper balls and naps hard after a busy morning. Her foster family is helping her practise gentle play.", partner));
        var date = DateTime.UtcNow.AddHours(8).Date.AddDays(10).AddHours(11);
        db.Events.Add(new OrganizationEvent
        {
            Organization = north,
            EventName = "Meet the foster families",
            EventDescription = "Meet the volunteers, ask about settling a pet in, and learn how to arrange a first introduction.",
            Location = "Northside welcome room, Bishan",
            StartDateTime = date,
            EndDateTime = date.AddHours(2)
        });
        await db.SaveChangesAsync();
        string filename = db.Database.IsSqlServer() ? "demo-credentials-sqlserver.txt" : "demo-credentials.txt";
        string credentials = Path.Combine(dataDir, filename);
        await File.WriteAllTextAsync(credentials,
            $"Local development accounts\nadmin@adoption.test — Admin\nstaff@adoption.test — Northside staff\neast@adoption.test — East Coast staff\nadopter@adoption.test — Adopter\nPassword: {password}\n");
        if (!OperatingSystem.IsWindows())
            File.SetUnixFileMode(credentials, UnixFileMode.UserRead | UnixFileMode.UserWrite);
        await tx.CommitAsync();
    }
    public static void Check(IdentityResult result)
    {
        if (!result.Succeeded)
            throw new InvalidOperationException(string.Join(" ", result.Errors.Select(e => e.Description)));
    }
}
