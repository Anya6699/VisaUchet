namespace VisaUchet.Tests.Domain;

public class ControlDateCalculatorTests
{
    private static readonly DateOnly Friday = new(2026, 11, 20);
    private static readonly DateOnly Monday = new(2026, 11, 16);
    private readonly ControlDateCalculator _calculator = new([]);

    [Fact]
    public void Constructor_NullHolidays_Throws() => Assert.Throws<ArgumentNullException>(() => new ControlDateCalculator(null!));

    [Fact]
    public void Calculate_RegularFromMonday_ReturnsNextMonday() =>
        Assert.Equal(new DateOnly(2026, 11, 23), _calculator.Calculate(Monday, urgent: false));

    [Fact]
    public void Calculate_RegularFromFriday_SkipsWeekend() =>
        Assert.Equal(new DateOnly(2026, 11, 27), _calculator.Calculate(Friday, urgent: false));

    [Fact]
    public void Calculate_UrgentFromFriday_ReturnsTuesday() =>
        Assert.Equal(new DateOnly(2026, 11, 24), _calculator.Calculate(Friday, urgent: true));

    [Fact]
    public void Calculate_HolidayIsNotCounted() =>
        Assert.Equal(new DateOnly(2026, 11, 25), new ControlDateCalculator([new DateOnly(2026, 11, 23)]).Calculate(Friday, urgent: true));

    [Fact]
    public void AddWorkingDays_Zero_ReturnsSameDate() => Assert.Equal(Friday, _calculator.AddWorkingDays(Friday, 0));

    [Fact]
    public void AddWorkingDays_Negative_Throws() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => _calculator.AddWorkingDays(Friday, -1));

    [Fact]
    public void WorkingDaysBetween_CountsOnlyWorkingDays() =>
        Assert.Equal(5, _calculator.WorkingDaysBetween(Friday, new DateOnly(2026, 11, 27)));

    [Fact]
    public void WorkingDaysBetween_SameDay_ReturnsZero() => Assert.Equal(0, _calculator.WorkingDaysBetween(Friday, Friday));

    [Fact]
    public void WorkingDaysBetween_EndBeforeStart_ReturnsZero() =>
        Assert.Equal(0, _calculator.WorkingDaysBetween(Friday, Monday));

    [Theory]
    [InlineData(2026, 11, 16, true)]
    [InlineData(2026, 11, 21, false)]
    [InlineData(2026, 11, 22, false)]
    public void IsWorkingDay_ByDayOfWeek(int year, int month, int day, bool expected) =>
        Assert.Equal(expected, _calculator.IsWorkingDay(new DateOnly(year, month, day)));

    [Fact]
    public void IsWorkingDay_Holiday_ReturnsFalse() =>
        Assert.False(new ControlDateCalculator([new DateOnly(2027, 1, 7)]).IsWorkingDay(new DateOnly(2027, 1, 7)));
}
