using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;

namespace AdoptionCenter.Models;

public enum Species
{
    Cat, Dog
}
public enum Gender
{
    Female, Male, Unknown
}
public enum PetStatus
{
    Available, OnHold, Adopted
}
public enum ApplicationStatus
{
    Pending, Approved, Declined, Withdrawn
}
public enum HousingType
{
    HDB, Condominium, Landed, Other
}
public enum EventStatus
{
    Scheduled, Cancelled, Completed
}

public static class Roles
{
    public const string Adopter = "Adopter", Staff = "Staff", Admin = "Admin";
    public const string Team = Staff + "," + Admin;
    public static readonly string[] All = [Adopter, Staff, Admin];
}

public class AppUser : IdentityUser
{
    [MaxLength(100)] public string FullName { get; set; } = "";
    [MaxLength(250)]
    public string? Address
    {
        get; set;
    }
    public DateTime CreatedDate { get; set; } = DateTime.UtcNow;
    public int? OrgId
    {
        get; set;
    }
    public Organization? Organization
    {
        get; set;
    }
}

public class Organization
{
    public int OrgId
    {
        get; set;
    }
    [MaxLength(100)] public string OrgName { get; set; } = "";
    [MaxLength(100)] public string ContactPerson { get; set; } = "";
    [MaxLength(200)] public string Email { get; set; } = "";
    [MaxLength(24)] public string PhoneNumber { get; set; } = "";
    [MaxLength(250)] public string Address { get; set; } = "";
    [ConcurrencyCheck] public Guid Version { get; set; } = Guid.NewGuid();
}

public class Pet
{
    public int PetId
    {
        get; set;
    }
    [MaxLength(80)] public string PetName { get; set; } = "";
    public Species Species
    {
        get; set;
    }
    [MaxLength(90)] public string Breed { get; set; } = "";
    public Gender Gender
    {
        get; set;
    }
    public int AgeMonths
    {
        get; set;
    }
    [MaxLength(60)] public string Colour { get; set; } = "";
    public bool HdbApproved
    {
        get; set;
    }
    [MaxLength(2000)] public string Description { get; set; } = "";
    public PetStatus AdoptionStatus
    {
        get; set;
    }
    [MaxLength(500)]
    public string? ImageUrl
    {
        get; set;
    }
    public int OrgId
    {
        get; set;
    }
    public Organization Organization { get; set; } = null!;
    public string ListedByUserId { get; set; } = "";
    public AppUser ListedBy { get; set; } = null!;
    [ConcurrencyCheck] public Guid Version { get; set; } = Guid.NewGuid();
}

public class AdoptionApplication
{
    public int ApplicationId
    {
        get; set;
    }
    public DateTime ApplicationDate { get; set; } = DateTime.UtcNow;
    public ApplicationStatus ApplicationStatus
    {
        get; set;
    }
    public HousingType HousingType
    {
        get; set;
    }
    public bool HasPetExperience
    {
        get; set;
    }
    public bool OtherPetsAtHome
    {
        get; set;
    }
    [MaxLength(1200)] public string Remarks { get; set; } = "";
    [MaxLength(24)] public string ContactPhone { get; set; } = "";
    public string UserId { get; set; } = "";
    public AppUser User { get; set; } = null!;
    public int PetId
    {
        get; set;
    }
    public Pet Pet { get; set; } = null!;
    public int OrgId
    {
        get; set;
    }
    public Organization Organization { get; set; } = null!;
    public string? ReviewedByUserId
    {
        get; set;
    }
    public AppUser? ReviewedBy
    {
        get; set;
    }
    [ConcurrencyCheck] public Guid Version { get; set; } = Guid.NewGuid();
}

public class OrganizationEvent
{
    public int EventId
    {
        get; set;
    }
    [MaxLength(120)] public string EventName { get; set; } = "";
    [MaxLength(1400)] public string EventDescription { get; set; } = "";
    // Local wall-clock times in Singapore, as entered on the event form.
    public DateTime StartDateTime
    {
        get; set;
    }
    public DateTime EndDateTime
    {
        get; set;
    }
    [MaxLength(180)] public string Location { get; set; } = "";
    public EventStatus EventStatus
    {
        get; set;
    }
    public int OrgId
    {
        get; set;
    }
    public Organization Organization { get; set; } = null!;
    [ConcurrencyCheck] public Guid Version { get; set; } = Guid.NewGuid();
}

public class UserReview
{
    public int ReviewId
    {
        get; set;
    }
    public int Rating
    {
        get; set;
    }
    [MaxLength(1000)] public string Comment { get; set; } = "";
    public DateTime ReviewDate { get; set; } = DateTime.UtcNow;
    public string UserId { get; set; } = "";
    public AppUser User { get; set; } = null!;
    public int OrgId
    {
        get; set;
    }
    public Organization Organization { get; set; } = null!;
    [ConcurrencyCheck] public Guid Version { get; set; } = Guid.NewGuid();
}
