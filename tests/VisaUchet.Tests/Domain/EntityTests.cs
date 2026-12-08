namespace VisaUchet.Tests.Domain;

public class ApplicantTests
{
    [Fact]
    public void HasValidPassport_NinetyDaysAfterVisa_ReturnsTrue()
    {
        var applicant = TestData.Applicant();

        Assert.True(applicant.HasValidPassport(applicant.PassportExpiry.AddDays(-DomainConstants.PassportReserveDays)));
    }

    [Fact]
    public void UpdatePassport_EmptyNumber_Throws() =>
        Assert.ThrowsAny<ArgumentException>(() => TestData.Applicant().UpdatePassport(" ", TestData.Today));
}

public class VisaApplicationTests
{
    [Fact]
    public void ChangeStatus_AllowedTransition_AddsHistory()
    {
        var application = TestData.Application();

        application.ChangeStatus(ApplicationStatus.InReview, TestData.Consul, null, FixedClock.Monday);

        Assert.Equal(ApplicationStatus.InReview, application.Status);
        Assert.Equal(2, application.History.Count);
    }

    [Fact]
    public void ChangeStatus_ForbiddenTransition_Throws()
    {
        var application = TestData.Application();

        Assert.Throws<DomainException>(() => application.ChangeStatus(ApplicationStatus.Issued, TestData.Consul, null, FixedClock.Monday));
        Assert.Equal(ApplicationStatus.Registered, application.Status);
    }

    [Fact]
    public void Register_EmptyLogin_Throws()
    {
        var application = new VisaApplication { Number = "VZ-2026-000009", Applicant = TestData.Applicant(), Requested = TestData.Input().ToParameters() };

        Assert.ThrowsAny<ArgumentException>(() => application.Register(" "));
    }
}

public class IssuedVisaTests
{
    [Fact]
    public void Cancel_ValidVisa_MarksCancelled()
    {
        var visa = TestData.IssuedVisa();

        visa.Cancel("Подложные документы", TestData.Today);

        Assert.Equal(VisaState.Cancelled, visa.State);
    }

    [Fact]
    public void Cancel_BeforeIssueDate_Throws() =>
        Assert.Throws<DomainException>(() => TestData.IssuedVisa().Cancel("Ошибка в данных", TestData.Today.AddDays(-1)));
}

public class EmployeeTests
{
    [Fact]
    public void CanOpen_OperatorRegistration_ReturnsTrue() =>
        Assert.True(TestData.Employee(Role.Operator).CanOpen(FormCode.Registration));

    [Fact]
    public void RegisterFailedLogin_FifthAttempt_LocksAccount()
    {
        var employee = TestData.Employee();

        for (var i = 0; i < Employee.MaxFailedAttempts; i++)
        {
            employee.RegisterFailedLogin(FixedClock.Monday);
        }

        Assert.True(employee.IsLockedOut(FixedClock.Monday));
    }
}
