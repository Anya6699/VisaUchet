namespace VisaUchet.Tests.Domain;

public class ApplicantTests
{
    [Fact]
    public void Constructor_SetsProperties()
    {
        var applicant = TestData.Applicant(7);

        Assert.Equal(7, applicant.Id);
        Assert.Equal("GBR", applicant.Citizenship);
        Assert.Equal(Sex.M, applicant.Sex);
    }

    [Fact]
    public void FullName_ReturnsLastAndFirstName() => Assert.Equal("SMITH JOHN", TestData.Applicant().FullName());

    [Fact]
    public void HasValidPassport_ExactlyNinetyDaysReserve_ReturnsTrue()
    {
        var applicant = TestData.Applicant();
        var visaEnd = applicant.PassportExpiry.AddDays(-DomainConstants.PassportReserveDays);

        Assert.True(applicant.HasValidPassport(visaEnd));
    }

    [Fact]
    public void HasValidPassport_LessThanNinetyDaysReserve_ReturnsFalse()
    {
        var applicant = TestData.Applicant();
        var visaEnd = applicant.PassportExpiry.AddDays(-DomainConstants.PassportReserveDays + 1);

        Assert.False(applicant.HasValidPassport(visaEnd));
    }

    [Fact]
    public void IsSamePerson_SameDataInOtherCase_ReturnsTrue() =>
        Assert.True(TestData.Applicant().IsSamePerson("smith", "john", new DateOnly(1990, 5, 1), "gbr"));

    [Theory]
    [InlineData("SMYTH", "JOHN", "GBR", 1)]
    [InlineData("SMITH", "JON", "GBR", 1)]
    [InlineData("SMITH", "JOHN", "USA", 1)]
    [InlineData("SMITH", "JOHN", "GBR", 2)]
    public void IsSamePerson_AnyFieldDiffers_ReturnsFalse(string last, string first, string citizenship, int birthDay) =>
        Assert.False(TestData.Applicant().IsSamePerson(last, first, new DateOnly(1990, 5, birthDay), citizenship));

    [Fact]
    public void UpdatePassport_NewData_ReplacesNumberAndExpiry()
    {
        var applicant = TestData.Applicant();

        applicant.UpdatePassport("AB1234567", TestData.Today.AddYears(10));

        Assert.Equal("AB1234567", applicant.PassportNumber);
        Assert.Equal(TestData.Today.AddYears(10), applicant.PassportExpiry);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void UpdatePassport_EmptyNumber_Throws(string number) =>
        Assert.ThrowsAny<ArgumentException>(() => TestData.Applicant().UpdatePassport(number, TestData.Today));
}
