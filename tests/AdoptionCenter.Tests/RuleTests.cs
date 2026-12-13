using System.ComponentModel.DataAnnotations;
using AdoptionCenter.Models;
using Xunit;

namespace AdoptionCenter.Tests;

public class RuleTests
{
    private static bool Valid(object form) => Validator.TryValidateObject(form, new ValidationContext(form), [], true);

    [Theory]
    [InlineData(0, "Under 1 month")]
    [InlineData(1, "1 month")]
    [InlineData(11, "11 months")]
    [InlineData(12, "1 year")]
    [InlineData(13, "1 year, 1 month")]
    [InlineData(36, "3 years")]
    public void PetAgeUsesReadableUnits(int months, string expected) => Assert.Equal(expected, Display.Age(months));

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, true)]
    [InlineData(5, true)]
    [InlineData(6, false)]
    public void ReviewRatingBoundaries(int rating, bool expected) =>
        Assert.Equal(expected, Valid(new ReviewForm { Rating = rating, Comment = "A patient and welcoming team." }));

    [Theory]
    [InlineData(-1, false)]
    [InlineData(0, false)]
    [InlineData(1, true)]
    public void EventEndMustFollowStart(int delta, bool expected)
    {
        var start = new DateTime(2027, 1, 10, 10, 0, 0);
        Assert.Equal(expected, Valid(new EventForm
        {
            EventName = "Meet the cats",
            EventDescription = "A foster family meetup.",
            StartDateTime = start,
            EndDateTime = start.AddMinutes(delta),
            Location = "Partner room",
            OrgId = 1
        }));
    }
}
