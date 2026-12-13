namespace AdoptionCenter.Models;

public static class Display
{
    public static string Age(int months)
    {
        if (months == 0)
            return "Under 1 month";
        string Unit(int n, string unit) => n == 1 ? $"1 {unit}" : $"{n} {unit}s";
        if (months < 12)
            return Unit(months, "month");
        int years = months / 12, remainder = months % 12;
        return remainder == 0 ? Unit(years, "year") : $"{Unit(years, "year")}, {Unit(remainder, "month")}";
    }
    public static string Status(PetStatus status) => status == PetStatus.OnHold ? "On hold" : status.ToString();
    public static string Status(ApplicationStatus status) => status switch
    {
        ApplicationStatus.Pending => "Pending review",
        ApplicationStatus.Declined => "Not approved",
        _ => status.ToString()
    };
    public static DateTime Singapore(DateTime utc) => DateTime.SpecifyKind(utc, DateTimeKind.Utc).AddHours(8);
}
public record HomePage(Pet? Featured, List<Pet> Pets);
public record BrowsePage(List<Pet> Pets, string? Name, Species? Species, bool Hdb, string Status);
public record PartnerPage(Organization Org, List<Pet> Pets, List<OrganizationEvent> Events, List<UserReview> Reviews);
public record QueueRow(int Id, string Pet, string Applicant, string Organization, string Status, DateTime Submitted);
public record UserRow(string Id, string FullName, string Email, string Role, string Organization);
public record PortalPage(int Pets, int Pending, int Events, List<QueueRow> Recent);
