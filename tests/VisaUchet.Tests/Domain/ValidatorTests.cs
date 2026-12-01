namespace VisaUchet.Tests.Domain;

public class RegistrationValidatorTests
{
    private static ValidationResult Check(ApplicationInput input) => RegistrationValidator.Validate(input, TestData.Today);

    private static void AssertError(ApplicationInput input, string field) =>
        Assert.Contains(Check(input).Errors, e => e.Field == field);

    [Fact]
    public void Validate_CorrectInput_IsValid() => Assert.True(Check(TestData.Input()).IsValid);

    [Fact]
    public void Validate_Null_Throws() =>
        Assert.Throws<ArgumentNullException>(() => RegistrationValidator.Validate(null!, TestData.Today));

    [Theory]
    [InlineData("ANNA-MARIA")]
    [InlineData("VAN DER BERG")]
    [InlineData("smith")]
    public void Validate_LatinNameWithHyphenOrSpace_IsValid(string lastName) =>
        Assert.True(Check(TestData.Input() with { LastName = lastName }).IsValid);

    [Theory]
    [InlineData("SMITH1")]
    [InlineData("ИВАНОВ")]
    [InlineData("O'BRIEN")]
    [InlineData("SMITH-")]
    [InlineData("")]
    [InlineData("   ")]
    public void Validate_WrongLastName_ReturnsLastNameError(string lastName) =>
        AssertError(TestData.Input() with { LastName = lastName }, Fields.LastName);

    [Fact]
    public void Validate_FirstNameLongerThan40_ReturnsError() =>
        AssertError(TestData.Input() with { FirstName = new string('A', DomainConstants.NameMaxLength + 1) }, Fields.FirstName);

    [Fact]
    public void Validate_FirstName40Chars_IsValid() =>
        Assert.True(Check(TestData.Input() with { FirstName = new string('A', DomainConstants.NameMaxLength) }).IsValid);

    [Fact]
    public void Validate_BirthDateInFuture_ReturnsError() =>
        AssertError(TestData.Input() with { BirthDate = TestData.Today.AddDays(1) }, Fields.BirthDate);

    [Theory]
    [InlineData("ZZZ")]
    [InlineData("GB")]
    public void Validate_UnknownCountry_ReturnsCitizenshipError(string code) =>
        AssertError(TestData.Input() with { Citizenship = code }, Fields.Citizenship);

    [Theory]
    [InlineData("1234")]
    [InlineData("1234567890")]
    [InlineData("AB-12345")]
    [InlineData("")]
    public void Validate_WrongPassportNumber_ReturnsError(string number) =>
        AssertError(TestData.Input() with { PassportNumber = number }, Fields.PassportNumber);

    [Fact]
    public void Validate_PassportExpiresTooSoon_ReturnsExpiryError()
    {
        var input = TestData.Input();

        AssertError(input with { PassportExpiry = input.ValidTo.AddDays(30) }, Fields.PassportExpiry);
    }

    [Fact]
    public void ValidateData_ShortPassport_IsCheckedSeparately()
    {
        var input = TestData.Input();

        Assert.True(RegistrationValidator.ValidateData(input with { PassportExpiry = input.ValidTo }, TestData.Today).IsValid);
    }

    [Fact]
    public void ValidateData_Null_Throws() =>
        Assert.Throws<ArgumentNullException>(() => RegistrationValidator.ValidateData(null!, TestData.Today));

    [Fact]
    public void IsPassportTermSufficient_ExactlyNinetyDays_ReturnsTrue()
    {
        var input = TestData.Input();

        Assert.True(RegistrationValidator.IsPassportTermSufficient(input with { PassportExpiry = input.ValidTo.AddDays(90) }));
    }

    [Fact]
    public void IsPassportTermSufficient_EightyNineDays_ReturnsFalse()
    {
        var input = TestData.Input();

        Assert.False(RegistrationValidator.IsPassportTermSufficient(input with { PassportExpiry = input.ValidTo.AddDays(89) }));
    }

    [Fact]
    public void IsPassportTermSufficient_Null_Throws() =>
        Assert.Throws<ArgumentNullException>(() => RegistrationValidator.IsPassportTermSufficient(null!));

    [Fact]
    public void RequiredPassportExpiry_IsVisaEndPlusNinetyDays()
    {
        var input = TestData.Input();

        Assert.Equal(input.ValidTo.AddDays(90), RegistrationValidator.RequiredPassportExpiry(input));
    }

    [Fact]
    public void Validate_UnknownCategory_ReturnsError() =>
        AssertError(TestData.Input() with { Category = "отдых" }, Fields.Category);

    [Fact]
    public void Validate_TypeDNotMultiple_ReturnsMultiplicityError() =>
        AssertError(TestData.Input(VisaType.D, 180) with { Multiplicity = Multiplicity.Single }, Fields.Multiplicity);

    [Fact]
    public void Validate_StartInPast_ReturnsError() =>
        AssertError(TestData.Input() with { ValidFrom = TestData.Today.AddDays(-1) }, Fields.ValidFrom);

    [Fact]
    public void Validate_EndNotAfterStart_ReturnsError()
    {
        var input = TestData.Input();

        AssertError(input with { ValidTo = input.ValidFrom }, Fields.ValidTo);
    }

    [Theory]
    [InlineData(VisaType.B, 365, true)]
    [InlineData(VisaType.B, 366, false)]
    [InlineData(VisaType.C, 90, true)]
    [InlineData(VisaType.C, 91, false)]
    [InlineData(VisaType.D, 91, true)]
    [InlineData(VisaType.D, 90, false)]
    public void Validate_PeriodLimitsByType(VisaType type, int days, bool valid) =>
        Assert.Equal(valid, Check(TestData.Input(type, days)).IsValid);

    [Fact]
    public void Validate_StayLongerThanPeriod_ReturnsStayError() =>
        AssertError(TestData.Input() with { StayDays = 15 }, Fields.StayDays);

    [Fact]
    public void Validate_StayZero_ReturnsStayError() => AssertError(TestData.Input() with { StayDays = 0 }, Fields.StayDays);

    [Fact]
    public void Validate_SeveralErrors_ReturnsAll() =>
        Assert.True(Check(TestData.Input() with { LastName = "", FirstName = "", Citizenship = "ZZZ" }).Errors.Count >= 3);

    [Theory]
    [InlineData(VisaType.B, 1, 365)]
    [InlineData(VisaType.C, 1, 90)]
    [InlineData(VisaType.D, 91, 1825)]
    public void PeriodLimits_ByVisaType(VisaType type, int min, int max) =>
        Assert.Equal((min, max), RegistrationValidator.PeriodLimits(type));
}

public class VisaIssueValidatorTests
{
    private static readonly VisaParameters Requested = TestData.Input().ToParameters();

    private static ValidationResult Check(VisaIssueInput visa, bool exists = false) => VisaIssueValidator.Validate(visa, Requested, exists);

    [Fact]
    public void Validate_SameAsRequested_IsValid() => Assert.True(Check(TestData.Visa(Requested)).IsValid);

    [Fact]
    public void Validate_ReducedParameters_IsValid() =>
        Assert.True(Check(TestData.Visa(Requested) with { ValidTo = Requested.ValidTo.AddDays(-4), StayDays = 5 }).IsValid);

    [Fact]
    public void Validate_NullVisa_Throws() => Assert.Throws<ArgumentNullException>(() => VisaIssueValidator.Validate(null!, Requested, false));

    [Fact]
    public void Validate_NullRequested_Throws() =>
        Assert.Throws<ArgumentNullException>(() => VisaIssueValidator.Validate(TestData.Visa(Requested), null!, false));

    [Theory]
    [InlineData("BLR123")]
    [InlineData("RUS1234567")]
    [InlineData("blr1234567")]
    [InlineData("BLR12345678")]
    [InlineData("")]
    public void Validate_WrongNumberFormat_ReturnsNumberError(string number) =>
        Assert.Contains(Check(TestData.Visa(Requested, number)).Errors, e => e.Field == Fields.VisaNumber);

    [Fact]
    public void Validate_DuplicateNumber_ReturnsNumberError() =>
        Assert.Contains(Check(TestData.Visa(Requested), exists: true).Errors, e => e.Field == Fields.VisaNumber);

    [Fact]
    public void Validate_EndsLaterThanRequested_ReturnsError() =>
        Assert.Contains(Check(TestData.Visa(Requested) with { ValidTo = Requested.ValidTo.AddDays(1) }).Errors, e => e.Field == Fields.ValidFrom);

    [Fact]
    public void Validate_EndBeforeStart_ReturnsError() =>
        Assert.Contains(Check(TestData.Visa(Requested) with { ValidTo = Requested.ValidFrom.AddDays(-1) }).Errors, e => e.Field == Fields.ValidTo);

    [Fact]
    public void Validate_MultiplicityAboveRequested_ReturnsError() =>
        Assert.Contains(Check(TestData.Visa(Requested) with { Multiplicity = Multiplicity.Multiple }).Errors, e => e.Field == Fields.Multiplicity);

    [Theory]
    [InlineData(0)]
    [InlineData(15)]
    public void Validate_WrongStay_ReturnsError(int stay) =>
        Assert.Contains(Check(TestData.Visa(Requested) with { StayDays = stay }).Errors, e => e.Field == Fields.StayDays);

    [Theory]
    [InlineData(0.0)]
    [InlineData(999.99)]
    public void Validate_FeeOnBoundary_IsValid(double fee) => Assert.True(Check(TestData.Visa(Requested) with { Fee = (decimal)fee }).IsValid);

    [Theory]
    [InlineData(-1.0)]
    [InlineData(1000.0)]
    [InlineData(10.555)]
    public void Validate_WrongFee_ReturnsFeeError(double fee) =>
        Assert.Contains(Check(TestData.Visa(Requested) with { Fee = (decimal)fee }).Errors, e => e.Field == Fields.Fee);

    [Theory]
    [InlineData("RUB")]
    [InlineData("eur")]
    [InlineData("")]
    public void Validate_UnknownCurrency_ReturnsError(string currency) =>
        Assert.Contains(Check(TestData.Visa(Requested) with { Currency = currency }).Errors, e => e.Field == Fields.Currency);
}
