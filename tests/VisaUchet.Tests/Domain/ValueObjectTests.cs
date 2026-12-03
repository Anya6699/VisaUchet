namespace VisaUchet.Tests.Domain;

public class VisaParametersTests
{
    private static readonly VisaParameters Requested = new(VisaType.C, "турызм", Multiplicity.Single,
        new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 14), 14);

    [Fact]
    public void Constructor_SetsProperties()
    {
        Assert.Equal(VisaType.C, Requested.Type);
        Assert.Equal("турызм", Requested.Category);
        Assert.Equal(14, Requested.StayDays);
    }

    [Fact]
    public void PeriodDays_CountsBothEnds() => Assert.Equal(14, Requested.PeriodDays);

    [Fact]
    public void PeriodDays_OneDayVisa_ReturnsOne() =>
        Assert.Equal(1, (Requested with { ValidTo = Requested.ValidFrom }).PeriodDays);

    [Fact]
    public void IsWithin_SamePeriod_ReturnsTrue() => Assert.True(Requested.IsWithin(Requested));

    [Fact]
    public void IsWithin_ShorterPeriodInside_ReturnsTrue() =>
        Assert.True((Requested with { ValidFrom = Requested.ValidFrom.AddDays(2), ValidTo = Requested.ValidTo.AddDays(-2) }).IsWithin(Requested));

    [Fact]
    public void IsWithin_StartsEarlier_ReturnsFalse() =>
        Assert.False((Requested with { ValidFrom = Requested.ValidFrom.AddDays(-1) }).IsWithin(Requested));

    [Fact]
    public void IsWithin_EndsLater_ReturnsFalse() =>
        Assert.False((Requested with { ValidTo = Requested.ValidTo.AddDays(1) }).IsWithin(Requested));

    [Fact]
    public void Equality_SameValues_AreEqual() => Assert.Equal(Requested, Requested with { });
}

public class ApplicationInputTests
{
    [Fact]
    public void ToParameters_CopiesVisaFields()
    {
        var input = TestData.Input();

        var parameters = input.ToParameters();

        Assert.Equal(new VisaParameters(input.VisaType, input.Category, input.Multiplicity, input.ValidFrom, input.ValidTo, input.StayDays), parameters);
    }

    [Fact]
    public void Constructor_SetsPersonalData()
    {
        var input = TestData.Input(urgent: true);

        Assert.Equal("SMITH", input.LastName);
        Assert.True(input.IsUrgent);
    }

    [Fact]
    public void VisaIssueInput_Constructor_SetsProperties()
    {
        var visa = new VisaIssueInput("BLR0000001", TestData.Today, TestData.Today.AddDays(5), Multiplicity.Double, 6, 35.5m, "USD");

        Assert.Equal("BLR0000001", visa.VisaNumber);
        Assert.Equal(Multiplicity.Double, visa.Multiplicity);
        Assert.Equal(35.5m, visa.Fee);
    }

    [Fact]
    public void Fields_MatchPropertyNames()
    {
        Assert.Equal(nameof(ApplicationInput.PassportNumber), Fields.PassportNumber);
        Assert.Equal(nameof(VisaIssueInput.Fee), Fields.Fee);
    }
}

public class StatusHistoryTests
{
    [Fact]
    public void Constructor_SetsPropertiesAndDefaults()
    {
        var record = new StatusHistory { ApplicationNumber = "VZ-2026-000001", NewStatus = ApplicationStatus.InReview, EmployeeLogin = "consul" };

        Assert.Equal(0, record.Id);
        Assert.Null(record.OldStatus);
        Assert.Null(record.Comment);
        Assert.Equal(ApplicationStatus.InReview, record.NewStatus);
    }
}

public class DomainConstantsTests
{
    [Fact]
    public void Currencies_AreIso4217Codes() =>
        Assert.All(DomainConstants.Currencies, c => Assert.Matches("^[A-Z]{3}$", c));

    [Fact]
    public void Categories_AreTwelveDistinct() => Assert.Equal(12, DomainConstants.Categories.Distinct().Count());

    [Fact]
    public void ReviewTerms_UrgentShorterThanRegular() =>
        Assert.True(DomainConstants.UrgentReviewWorkingDays < DomainConstants.RegularReviewWorkingDays);
}
