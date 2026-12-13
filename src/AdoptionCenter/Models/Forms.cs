using System.ComponentModel.DataAnnotations;

namespace AdoptionCenter.Models;

public class LoginForm
{
    [Required, EmailAddress, StringLength(200)] public string Email { get; set; } = "";
    [Required, DataType(DataType.Password)] public string Password { get; set; } = "";
    public bool RememberMe
    {
        get; set;
    }
    public string? ReturnUrl
    {
        get; set;
    }
}
public class RegisterForm
{
    [Required, StringLength(100)] public string FullName { get; set; } = "";
    [Required, EmailAddress, StringLength(200)] public string Email { get; set; } = "";
    [Required, StringLength(128, MinimumLength = 8), DataType(DataType.Password)] public string Password { get; set; } = "";
    [Required, Compare(nameof(Password)), DataType(DataType.Password)] public string ConfirmPassword { get; set; } = "";
    public string? ReturnUrl
    {
        get; set;
    }
}
public class ProfileForm
{
    [Required, StringLength(100)] public string FullName { get; set; } = "";
    [Phone, StringLength(24)]
    public string? PhoneNumber
    {
        get; set;
    }
    [StringLength(250)]
    public string? Address
    {
        get; set;
    }
}

public class ApplicationForm
{
    [Required, EnumDataType(typeof(HousingType))]
    public HousingType? HousingType
    {
        get; set;
    }
    [Required, Phone, StringLength(24)] public string ContactPhone { get; set; } = "";
    public bool HasPetExperience
    {
        get; set;
    }
    public bool OtherPetsAtHome
    {
        get; set;
    }
    private string remarks = "";
    [Required, StringLength(1200, MinimumLength = 10)]
    public string Remarks
    {
        get => remarks; set => remarks = value?.Trim() ?? "";
    }
    [Range(typeof(bool), "true", "true", ErrorMessage = "Confirm the application details before continuing.")]
    public bool Confirmed
    {
        get; set;
    }
    public Guid Version
    {
        get; set;
    }
}
public class NewApplicationForm : ApplicationForm
{
    [Range(1, int.MaxValue)]
    public int PetId
    {
        get; set;
    }
}
public class DeskApplicationForm : NewApplicationForm
{
    [Required, EmailAddress, StringLength(200)] public string ApplicantEmail { get; set; } = "";
}
public class DecisionForm
{
    [Required, EnumDataType(typeof(ApplicationStatus))]
    public ApplicationStatus? Decision
    {
        get; set;
    }
    public Guid Version
    {
        get; set;
    }
}
public class PetForm : IValidatableObject
{
    [Required, StringLength(80)] public string PetName { get; set; } = "";
    [Required, EnumDataType(typeof(Species))]
    public Species? Species
    {
        get; set;
    }
    [Required, StringLength(90)] public string Breed { get; set; } = "";
    [Required, EnumDataType(typeof(Gender))]
    public Gender? Gender
    {
        get; set;
    }
    [Required, Range(0, 480)]
    public int? AgeMonths
    {
        get; set;
    }
    [Required, StringLength(60)] public string Colour { get; set; } = "";
    public bool HdbApproved
    {
        get; set;
    }
    [Required, StringLength(2000)] public string Description { get; set; } = "";
    [EnumDataType(typeof(PetStatus))]
    public PetStatus AdoptionStatus
    {
        get; set;
    }
    [StringLength(500)]
    public string? ImageUrl
    {
        get; set;
    }
    [Range(1, int.MaxValue)]
    public int OrgId
    {
        get; set;
    }
    public Guid Version
    {
        get; set;
    }
    public IEnumerable<ValidationResult> Validate(ValidationContext context)
    {
        if (!string.IsNullOrWhiteSpace(ImageUrl) &&
            !(System.Text.RegularExpressions.Regex.IsMatch(ImageUrl, @"^/images/[a-zA-Z0-9_-]+\.(webp|png|jpe?g)$") ||
              Uri.TryCreate(ImageUrl, UriKind.Absolute, out var uri) && uri.Scheme == "https" && uri.Host.Length > 0))
            yield return new("Use an HTTPS photo URL or an image from /images/.", [nameof(ImageUrl)]);
    }
}
public class OrganizationForm
{
    [Required, StringLength(100)] public string OrgName { get; set; } = "";
    [Required, StringLength(100)] public string ContactPerson { get; set; } = "";
    [Required, EmailAddress, StringLength(200)] public string Email { get; set; } = "";
    [Required, Phone, StringLength(24)] public string PhoneNumber { get; set; } = "";
    [Required, StringLength(250)] public string Address { get; set; } = "";
    public Guid Version
    {
        get; set;
    }
}
public class EventForm : IValidatableObject
{
    [Required, StringLength(120)] public string EventName { get; set; } = "";
    [Required, StringLength(1400)] public string EventDescription { get; set; } = "";
    [Required]
    public DateTime? StartDateTime
    {
        get; set;
    }
    [Required]
    public DateTime? EndDateTime
    {
        get; set;
    }
    [Required, StringLength(180)] public string Location { get; set; } = "";
    [EnumDataType(typeof(EventStatus))]
    public EventStatus EventStatus
    {
        get; set;
    }
    [Range(1, int.MaxValue)]
    public int OrgId
    {
        get; set;
    }
    public Guid Version
    {
        get; set;
    }
    public IEnumerable<ValidationResult> Validate(ValidationContext context)
    {
        if (EndDateTime <= StartDateTime)
            yield return new("The event must end after it starts.", [nameof(EndDateTime)]);
    }
}
public class ReviewForm
{
    [Range(1, 5)]
    public int Rating
    {
        get; set;
    }
    [Required, StringLength(1000)] public string Comment { get; set; } = "";
    public Guid Version
    {
        get; set;
    }
}
public class RoleForm
{
    [Required] public string Role { get; set; } = "";
    public int? OrgId
    {
        get; set;
    }
}
