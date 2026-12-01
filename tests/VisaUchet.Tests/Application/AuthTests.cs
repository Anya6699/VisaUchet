using VisaUchet.Application;

namespace VisaUchet.Tests.Application;

public class AuthServiceTests
{
    private readonly InMemoryEmployeeRepository _employees = new();
    private readonly FixedClock _clock = new();
    private readonly MemoryLog _log = new();
    private readonly AuthService _auth;

    public AuthServiceTests()
    {
        _employees.Add(TestData.Employee());
        _auth = new AuthService(_employees, _clock, _log);
    }

    [Fact]
    public void Constructor_NullRepository_Throws() => Assert.Throws<ArgumentNullException>(() => new AuthService(null!, _clock, _log));

    [Fact]
    public void Constructor_NullClock_Throws() => Assert.Throws<ArgumentNullException>(() => new AuthService(_employees, null!, _log));

    [Fact]
    public void Constructor_NullLog_Throws() => Assert.Throws<ArgumentNullException>(() => new AuthService(_employees, _clock, null!));

    [Fact]
    public void Login_CorrectPassword_ReturnsEmployee() => Assert.Equal(Role.ConsulOfficer, _auth.Login("consul", "Consul#2026").Role);

    [Fact]
    public void Login_LoginWithSpaces_IsTrimmed() => Assert.NotNull(_auth.Login("  consul ", "Consul#2026"));

    [Fact]
    public void Login_Success_ResetsFailedAttemptsAndSaves()
    {
        Assert.Throws<DomainException>(() => _auth.Login("consul", "wrong"));

        _auth.Login("consul", "Consul#2026");

        Assert.Equal(0, _employees.Employees[0].FailedAttempts);
        Assert.Equal(2, _employees.Updates);
    }

    [Theory]
    [InlineData("", "Consul#2026")]
    [InlineData("consul", "")]
    [InlineData("nobody", "Consul#2026")]
    [InlineData("consul", "wrong")]
    public void Login_WrongData_SameMessage(string login, string password) =>
        Assert.Equal(AuthService.InvalidCredentials, Assert.Throws<DomainException>(() => _auth.Login(login, password)).Message);

    [Fact]
    public void Login_FiveWrongAttempts_LocksAccount()
    {
        FailFiveTimes();

        var error = Assert.Throws<DomainException>(() => _auth.Login("consul", "Consul#2026"));
        Assert.Contains("неудачных попыток", error.Message);
    }

    [Fact]
    public void Login_AfterLockoutExpires_Succeeds()
    {
        FailFiveTimes();
        _clock.Now += Employee.LockoutDuration + TimeSpan.FromMinutes(1);

        Assert.NotNull(_auth.Login("consul", "Consul#2026"));
    }

    [Fact]
    public void Login_BlockedAccount_Throws()
    {
        _employees.Employees[0].IsBlocked = true;

        Assert.Contains("заблокирована", Assert.Throws<DomainException>(() => _auth.Login("consul", "Consul#2026")).Message);
    }

    [Fact]
    public void Login_NeverWritesPasswordToLog()
    {
        Assert.Throws<DomainException>(() => _auth.Login("consul", "wrong-secret"));
        _auth.Login("consul", "Consul#2026");

        Assert.DoesNotContain(_log.Messages, m => m.Contains("wrong-secret") || m.Contains("Consul#2026"));
        Assert.Equal(2, _log.Messages.Count);
    }

    private void FailFiveTimes()
    {
        for (var i = 0; i < Employee.MaxFailedAttempts; i++)
        {
            Assert.Throws<DomainException>(() => _auth.Login("consul", "wrong"));
        }
    }
}

public class UserAdminServiceTests
{
    private readonly InMemoryEmployeeRepository _employees = new();
    private readonly MemoryLog _log = new();
    private readonly UserAdminService _admin;

    public UserAdminServiceTests() => _admin = new UserAdminService(_employees, _log);

    [Fact]
    public void Constructor_NullRepository_Throws() => Assert.Throws<ArgumentNullException>(() => new UserAdminService(null!, _log));

    [Fact]
    public void Constructor_NullLog_Throws() => Assert.Throws<ArgumentNullException>(() => new UserAdminService(_employees, null!));

    [Fact]
    public void Create_ValidData_AddsEmployeeWithHash()
    {
        _admin.Create(" ivanov ", " Иванов И. И. ", Role.Operator, "Pass#2026");

        var employee = Assert.Single(_employees.Employees);
        Assert.Equal("ivanov", employee.Login);
        Assert.Equal("Иванов И. И.", employee.FullName);
        Assert.True(employee.VerifyPassword("Pass#2026"));
        Assert.DoesNotContain(_log.Messages, m => m.Contains("Pass#2026"));
    }

    [Fact]
    public void Create_ExistingLogin_Throws()
    {
        _admin.Create("ivanov", "Иванов И. И.", Role.Operator, "Pass#2026");

        Assert.Throws<DomainException>(() => _admin.Create("ivanov", "Другой", Role.Head, "Pass#2027"));
        Assert.Single(_employees.Employees);
    }

    [Theory]
    [InlineData("", "Иванов", "Pass#2026", "Login")]
    [InlineData("ivanov", " ", "Pass#2026", "FullName")]
    [InlineData("ivanov", "Иванов", "short", "Password")]
    [InlineData("ivan petrov", "Иванов", "Pass#2026", "Login")]
    [InlineData("иванов", "Иванов", "Pass#2026", "Login")]
    [InlineData("abcdefghijklmnopqrstuvwxyz12345", "Иванов", "Pass#2026", "Login")]
    public void Create_WrongData_ReturnsFieldError(string login, string fullName, string password, string field)
    {
        var error = Assert.Throws<DomainException>(() => _admin.Create(login, fullName, Role.Operator, password));

        Assert.Contains(error.Errors, e => e.Field == field);
        Assert.Empty(_employees.Employees);
    }

    [Fact]
    public void List_ReturnsAllEmployees()
    {
        _employees.Add(TestData.Employee());

        Assert.Single(_admin.List());
    }

    [Fact]
    public void SetBlocked_True_BlocksEmployee()
    {
        _employees.Add(TestData.Employee());

        _admin.SetBlocked("consul", true);

        Assert.True(_employees.Employees[0].IsBlocked);
        Assert.Equal(1, _employees.Updates);
    }

    [Fact]
    public void SetBlocked_False_AlsoClearsLockout()
    {
        var employee = TestData.Employee();
        employee.IsBlocked = true;
        employee.LockedUntil = FixedClock.Monday.AddMinutes(10);
        _employees.Add(employee);

        _admin.SetBlocked("consul", false);

        Assert.False(employee.IsBlocked);
        Assert.Null(employee.LockedUntil);
    }

    [Fact]
    public void SetRole_ChangesRole()
    {
        _employees.Add(TestData.Employee());

        _admin.SetRole(" consul ", Role.Head);

        Assert.Equal(Role.Head, _employees.Employees[0].Role);
    }

    [Fact]
    public void SetRole_UnknownLogin_Throws() => Assert.Throws<DomainException>(() => _admin.SetRole("nobody", Role.Head));

    [Fact]
    public void SetBlocked_EmptyLogin_Throws() => Assert.Throws<DomainException>(() => _admin.SetBlocked(" ", true));
}

public class RetentionServiceTests
{
    private readonly InMemoryApplicationRepository _repository = new();
    private readonly FixedClock _clock = new();
    private readonly MemoryLog _log = new();

    [Fact]
    public void Constructor_NullDependency_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => new RetentionService(null!, _clock, _log));
        Assert.Throws<ArgumentNullException>(() => new RetentionService(_repository, null!, _log));
        Assert.Throws<ArgumentNullException>(() => new RetentionService(_repository, _clock, null!));
    }

    [Fact]
    public void Apply_PassesOneAndTwoYearCutoffs()
    {
        new RetentionService(_repository, _clock, _log).Apply();

        Assert.Equal(FixedClock.Monday.AddYears(-1), _repository.PurgeArguments!.Value.ApplicationCutoff);
        Assert.Equal(TestData.Today.AddYears(-2), _repository.PurgeArguments!.Value.JournalCutoff);
    }

    [Fact]
    public void Apply_ReturnsAndLogsResult()
    {
        _repository.PurgeResult = new RetentionResult(3, 1);

        var result = new RetentionService(_repository, _clock, _log).Apply();

        Assert.Equal(new RetentionResult(3, 1), result);
        Assert.Contains("удалено заявок 3", Assert.Single(_log.Messages));
    }
}

public class ModelsTests
{
    [Fact]
    public void Records_KeepConstructorValues()
    {
        var application = TestData.Application();
        var summary = new ApplicationSummary("VZ-2026-000001", FixedClock.Monday, "SMITH JOHN", "123456789", ApplicationStatus.Registered, TestData.Today);
        var match = new ApplicantMatch(application.Applicant, 2);
        var result = new RegistrationResult("VZ-2026-000001", TestData.Today);
        var change = new StatusChange(application, application.History[0], null, null);
        var request = new StatusChangeRequest("VZ-2026-000001", ApplicationStatus.InReview, "Комментарий", null);
        var card = new ApplicationCard(application, 0, false, null, []);

        Assert.Equal("SMITH JOHN", summary.ApplicantName);
        Assert.Equal(2, match.PreviousApplications);
        Assert.Equal(TestData.Today, result.ControlDate);
        Assert.Same(application, change.Application);
        Assert.Equal("Комментарий", request.Comment);
        Assert.False(card.IsOverdue);
    }

    [Fact]
    public void JournalFilter_With_ChangesOnlyGivenValue()
    {
        var filter = new JournalFilter(TestData.Today, TestData.Today, null, null);

        Assert.Equal(new JournalFilter(TestData.Today, TestData.Today, VisaType.B, null), filter with { Type = VisaType.B });
    }

    [Fact]
    public void Clock_Today_IsDateOfNow()
    {
        IClock clock = new FixedClock { Now = new DateTime(2026, 12, 31, 23, 59, 0) };

        Assert.Equal(new DateOnly(2026, 12, 31), clock.Today);
    }
}
