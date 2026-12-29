using Xunit;
using Zen36.SharedKernel;

namespace Zen36.UnitTests;

public class BusinessTimeTests
{
    [Fact]
    public void Early_morning_in_Nairobi_is_already_the_new_day()
    {
        Assert.Equal(new DateOnly(2027, 2, 1), BusinessTime.DayOf(DateTimeOffset.Parse("2027-01-31T22:30:00Z")));
        Assert.Equal(new DateOnly(2027, 1, 31), BusinessTime.DayOf(DateTimeOffset.Parse("2027-01-31T20:59:59Z")));
        Assert.Equal(DateTimeOffset.Parse("2027-01-31T21:00:00Z"), BusinessTime.StartOf(new DateOnly(2027, 2, 1)));
    }

    [Fact]
    public void An_unknown_zone_is_refused() =>
        Assert.Throws<TimeZoneNotFoundException>(() => BusinessTime.Use("Africa/Nowhere"));
}
