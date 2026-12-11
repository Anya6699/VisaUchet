namespace VisaUchet.Tests.Domain;

public class RegistrationValidatorTests
{
    [Fact]
    public void Validate_CorrectInput_IsValid() =>
        Assert.True(RegistrationValidator.Validate(TestData.Input(), TestData.Today).IsValid);

    [Fact]
    public void Validate_CyrillicLastName_ReturnsError()
    {
        var result = RegistrationValidator.Validate(TestData.Input() with { LastName = "ИВАНОВ" }, TestData.Today);

        Assert.Contains(result.Errors, e => e.Field == Fields.LastName);
    }

    [Fact]
    public void Validate_UnknownCountryCode_ReturnsError()
    {
        var result = RegistrationValidator.Validate(TestData.Input() with { Citizenship = "ZZZ" }, TestData.Today);

        Assert.Contains(result.Errors, e => e.Field == Fields.Citizenship);
    }

    [Fact]
    public void Validate_ShortTermVisaLongerThan90Days_ReturnsError()
    {
        var result = RegistrationValidator.Validate(TestData.Input(VisaType.C, periodDays: 91), TestData.Today);

        Assert.Contains(result.Errors, e => e.Field == Fields.ValidTo);
    }
}

public class VisaIssueValidatorTests
{
    private static readonly VisaParameters Requested = TestData.Input().ToParameters();

    [Fact]
    public void Validate_SameAsRequested_IsValid() =>
        Assert.True(VisaIssueValidator.Validate(TestData.Visa(Requested), Requested, numberExists: false).IsValid);

    [Fact]
    public void Validate_WrongBlankNumber_ReturnsError()
    {
        var result = VisaIssueValidator.Validate(TestData.Visa(Requested, "RUS1234567"), Requested, numberExists: false);

        Assert.Contains(result.Errors, e => e.Field == Fields.VisaNumber);
    }
}
