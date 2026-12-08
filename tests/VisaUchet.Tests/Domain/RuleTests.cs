namespace VisaUchet.Tests.Domain;

public class StatusRulesTests
{
    [Fact]
    public void CanMove_RegisteredToInReview_ReturnsTrue() =>
        Assert.True(StatusRules.Default.CanMove(ApplicationStatus.Registered, ApplicationStatus.InReview));

    [Fact]
    public void CanMove_RegisteredToIssued_ReturnsFalse() =>
        Assert.False(StatusRules.Default.CanMove(ApplicationStatus.Registered, ApplicationStatus.Issued));
}

public class StatusNamesTests
{
    [Fact]
    public void CodeAndParse_EveryStatus_RoundTrip()
    {
        foreach (var status in Enum.GetValues<ApplicationStatus>())
        {
            Assert.Equal(status, StatusNames.Parse(StatusNames.Code(status)));
        }
    }

    [Fact]
    public void Parse_UnknownCode_Throws() => Assert.ThrowsAny<ArgumentException>(() => StatusNames.Parse("UNKNOWN"));
}

public class ControlDateCalculatorTests
{
    [Fact]
    public void Calculate_RegularFromFriday_SkipsWeekend() =>
        Assert.Equal(new DateOnly(2026, 11, 27), new ControlDateCalculator([]).Calculate(new DateOnly(2026, 11, 20), urgent: false));

    [Fact]
    public void AddWorkingDays_Negative_Throws() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new ControlDateCalculator([]).AddWorkingDays(TestData.Today, -1));
}

public class PasswordHasherTests
{
    [Fact]
    public void Verify_CorrectPassword_ReturnsTrue() =>
        Assert.True(PasswordHasher.Verify("Secret#123", PasswordHasher.Hash("Secret#123")));

    [Fact]
    public void Verify_DamagedHash_ReturnsFalse() => Assert.False(PasswordHasher.Verify("Secret#123", "PBKDF2$x$y$z"));
}
