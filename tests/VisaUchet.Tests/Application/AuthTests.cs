using VisaUchet.Application;

namespace VisaUchet.Tests.Application;

public class AuthServiceTests
{
    private readonly InMemoryEmployeeRepository _employees = new();
    private readonly AuthService _auth;

    public AuthServiceTests()
    {
        _employees.Add(TestData.Employee());
        _auth = new AuthService(_employees, new FixedClock(), new MemoryLog());
    }

    [Fact]
    public void Login_CorrectPassword_ReturnsEmployee() => Assert.Equal("consul", _auth.Login("consul", "Consul#2026").Login);

    [Fact]
    public void Login_WrongPassword_Throws() =>
        Assert.Equal(AuthService.InvalidCredentials, Assert.Throws<DomainException>(() => _auth.Login("consul", "wrong")).Message);
}

public class UserAdminServiceTests
{
    private readonly InMemoryEmployeeRepository _employees = new();
    private readonly UserAdminService _admin;

    public UserAdminServiceTests() => _admin = new UserAdminService(_employees, new MemoryLog());

    [Fact]
    public void Create_LoginWithSpace_Throws()
    {
        Assert.Throws<DomainException>(() => _admin.Create("ivan petrov", "Иванов И. И.", Role.Operator, "Pass#2026"));
        Assert.Empty(_employees.Employees);
    }

    [Fact]
    public void SetBlocked_False_ClearsLockout()
    {
        var employee = TestData.Employee();
        employee.LockedUntil = FixedClock.Monday.AddMinutes(10);
        _employees.Add(employee);

        _admin.SetBlocked("consul", false);

        Assert.Null(employee.LockedUntil);
    }
}
