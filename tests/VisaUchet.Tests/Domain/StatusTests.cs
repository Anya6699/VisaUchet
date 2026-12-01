namespace VisaUchet.Tests.Domain;

public class StatusRulesTests
{
    private readonly StatusRules _rules = new();

    [Fact]
    public void Default_IsSingleInstance() => Assert.Same(StatusRules.Default, StatusRules.Default);

    [Theory]
    [InlineData(ApplicationStatus.Registered, ApplicationStatus.InReview)]
    [InlineData(ApplicationStatus.Registered, ApplicationStatus.Returned)]
    [InlineData(ApplicationStatus.InReview, ApplicationStatus.Issued)]
    [InlineData(ApplicationStatus.InReview, ApplicationStatus.Refused)]
    [InlineData(ApplicationStatus.Interview, ApplicationStatus.InReview)]
    [InlineData(ApplicationStatus.OnApproval, ApplicationStatus.InReview)]
    [InlineData(ApplicationStatus.Issued, ApplicationStatus.Cancelled)]
    public void CanMove_AllowedTransition_ReturnsTrue(ApplicationStatus from, ApplicationStatus to) =>
        Assert.True(_rules.CanMove(from, to));

    [Theory]
    [InlineData(ApplicationStatus.Registered, ApplicationStatus.Issued)]
    [InlineData(ApplicationStatus.Refused, ApplicationStatus.InReview)]
    [InlineData(ApplicationStatus.Interview, ApplicationStatus.Issued)]
    [InlineData(ApplicationStatus.Cancelled, ApplicationStatus.Issued)]
    [InlineData(ApplicationStatus.InReview, ApplicationStatus.InReview)]
    public void CanMove_ForbiddenTransition_ReturnsFalse(ApplicationStatus from, ApplicationStatus to) =>
        Assert.False(_rules.CanMove(from, to));

    [Fact]
    public void AllowedFrom_InReview_ReturnsFiveStatuses() => Assert.Equal(5, _rules.AllowedFrom(ApplicationStatus.InReview).Count);

    [Theory]
    [InlineData(ApplicationStatus.Refused)]
    [InlineData(ApplicationStatus.Returned)]
    [InlineData(ApplicationStatus.Withdrawn)]
    [InlineData(ApplicationStatus.Cancelled)]
    public void IsFinal_FinalStatus_ReturnsTrueAndNoTransitions(ApplicationStatus status)
    {
        Assert.True(_rules.IsFinal(status));
        Assert.Empty(_rules.AllowedFrom(status));
    }

    [Theory]
    [InlineData(ApplicationStatus.Registered)]
    [InlineData(ApplicationStatus.Issued)]
    public void IsFinal_StatusWithTransitions_ReturnsFalse(ApplicationStatus status) => Assert.False(_rules.IsFinal(status));

    [Theory]
    [InlineData(ApplicationStatus.Returned, true)]
    [InlineData(ApplicationStatus.Cancelled, true)]
    [InlineData(ApplicationStatus.Refused, false)]
    [InlineData(ApplicationStatus.InReview, false)]
    public void RequiresComment_OnlyReturnAndCancel(ApplicationStatus status, bool expected) =>
        Assert.Equal(expected, _rules.RequiresComment(status));

    [Theory]
    [InlineData(ApplicationStatus.Issued, true)]
    [InlineData(ApplicationStatus.Refused, true)]
    [InlineData(ApplicationStatus.Cancelled, false)]
    [InlineData(ApplicationStatus.Withdrawn, false)]
    public void IsDecision_OnlyIssuedAndRefused(ApplicationStatus status, bool expected) =>
        Assert.Equal(expected, _rules.IsDecision(status));

    [Theory]
    [InlineData(ApplicationStatus.Registered, true)]
    [InlineData(ApplicationStatus.InReview, true)]
    [InlineData(ApplicationStatus.Interview, true)]
    [InlineData(ApplicationStatus.OnApproval, true)]
    [InlineData(ApplicationStatus.Issued, false)]
    [InlineData(ApplicationStatus.Refused, false)]
    public void IsPending_WaitingForDecision(ApplicationStatus status, bool expected) =>
        Assert.Equal(expected, _rules.IsPending(status));
}

public class StatusNamesTests
{
    public static readonly ApplicationStatus[] AllStatuses = Enum.GetValues<ApplicationStatus>();

    [Fact]
    public void Of_EveryStatus_HasDistinctName() =>
        Assert.Equal(AllStatuses.Length, AllStatuses.Select(StatusNames.Of).Distinct().Count());

    [Fact]
    public void CodeAndParse_EveryStatus_RoundTrip() =>
        Assert.All(AllStatuses, s => Assert.Equal(s, StatusNames.Parse(StatusNames.Code(s))));

    [Fact]
    public void Code_Issued_ReturnsStorageCode() => Assert.Equal("ISSUED", StatusNames.Code(ApplicationStatus.Issued));

    [Theory]
    [InlineData("UNKNOWN")]
    [InlineData("issued")]
    [InlineData("")]
    public void Parse_UnknownCode_ThrowsArgumentException(string code) =>
        Assert.ThrowsAny<ArgumentException>(() => StatusNames.Parse(code));

    [Fact]
    public void Of_Role_ReturnsRussianName() => Assert.Equal("Руководитель", StatusNames.Of(Role.Head));

    [Fact]
    public void Of_EveryRole_HasName() => Assert.All(Enum.GetValues<Role>(), r => Assert.False(string.IsNullOrEmpty(StatusNames.Of(r))));

    [Theory]
    [InlineData(Multiplicity.Single, "1")]
    [InlineData(Multiplicity.Double, "2")]
    [InlineData(Multiplicity.Multiple, "ШМ/MULT")]
    public void Of_Multiplicity_ReturnsVisaMark(Multiplicity value, string expected) => Assert.Equal(expected, StatusNames.Of(value));

    [Theory]
    [InlineData(VisaState.Valid, "Действительна")]
    [InlineData(VisaState.Cancelled, "Аннулирована")]
    public void Of_VisaState_ReturnsName(VisaState state, string expected) => Assert.Equal(expected, StatusNames.Of(state));
}

public class CountriesTests
{
    [Fact]
    public void Codes_AreUniqueAlpha3() =>
        Assert.All(Countries.Codes, c => Assert.Matches("^[A-Z]{3}$", c));

    [Fact]
    public void Codes_ContainNoDuplicates() => Assert.Equal(Countries.Codes.Count, Countries.Codes.Distinct().Count());

    [Theory]
    [InlineData("BLR")]
    [InlineData("USA")]
    [InlineData("XXA")]
    public void IsKnown_IsoCode_ReturnsTrue(string code) => Assert.True(Countries.IsKnown(code));

    [Theory]
    [InlineData("ZZZ")]
    [InlineData("blr")]
    [InlineData("BY")]
    [InlineData("")]
    public void IsKnown_WrongCode_ReturnsFalse(string code) => Assert.False(Countries.IsKnown(code));

    [Fact]
    public void IsKnown_Null_ReturnsFalse() => Assert.False(Countries.IsKnown(null));

    [Fact]
    public void Display_CodeWithRussianName_AddsName() => Assert.Equal("BLR – Беларусь", Countries.Display("BLR"));

    [Fact]
    public void Display_CodeWithoutRussianName_ReturnsCode() => Assert.Equal("ZWE", Countries.Display("ZWE"));

    [Fact]
    public void Display_Null_Throws() => Assert.ThrowsAny<ArgumentException>(() => Countries.Display(null!));
}
