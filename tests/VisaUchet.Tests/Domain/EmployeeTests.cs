namespace VisaUchet.Tests.Domain;

public class EmployeeTests
{
    private static readonly DateTime Now = FixedClock.Monday;

    [Fact]
    public void Constructor_NewEmployee_IsNotBlockedOrLocked()
    {
        var employee = TestData.Employee();

        Assert.False(employee.IsBlocked);
        Assert.Equal(0, employee.FailedAttempts);
        Assert.Null(employee.LockedUntil);
    }

    [Theory]
    [InlineData(Role.Operator, FormCode.Registration, true)]
    [InlineData(Role.Operator, FormCode.ApplicationCard, true)]
    [InlineData(Role.Operator, FormCode.StatusChange, false)]
    [InlineData(Role.ConsulOfficer, FormCode.StatusChange, true)]
    [InlineData(Role.ConsulOfficer, FormCode.VisaJournal, true)]
    [InlineData(Role.ConsulOfficer, FormCode.Report, false)]
    [InlineData(Role.Head, FormCode.Report, true)]
    [InlineData(Role.Head, FormCode.Registration, false)]
    [InlineData(Role.Admin, FormCode.Users, true)]
    [InlineData(Role.Admin, FormCode.ApplicationCard, true)]
    [InlineData(Role.Admin, FormCode.StatusChange, false)]
    public void CanOpen_FollowsRoleMatrix(Role role, FormCode form, bool expected) =>
        Assert.Equal(expected, new Employee { Login = "x", FullName = "x", Role = role, PasswordHash = "x" }.CanOpen(form));

    [Fact]
    public void VerifyPassword_Correct_ReturnsTrue() => Assert.True(TestData.Employee().VerifyPassword("Consul#2026"));

    [Fact]
    public void VerifyPassword_Wrong_ReturnsFalse() => Assert.False(TestData.Employee().VerifyPassword("consul#2026"));

    [Fact]
    public void IsLockedOut_NoLock_ReturnsFalse() => Assert.False(TestData.Employee().IsLockedOut(Now));

    [Fact]
    public void IsLockedOut_LockInFuture_ReturnsTrue()
    {
        var employee = TestData.Employee();
        employee.LockedUntil = Now.AddMinutes(1);

        Assert.True(employee.IsLockedOut(Now));
    }

    [Fact]
    public void IsLockedOut_LockExpired_ReturnsFalse()
    {
        var employee = TestData.Employee();
        employee.LockedUntil = Now;

        Assert.False(employee.IsLockedOut(Now));
    }

    [Fact]
    public void RegisterFailedLogin_BelowLimit_CountsAttempt()
    {
        var employee = TestData.Employee();

        employee.RegisterFailedLogin(Now);

        Assert.Equal(1, employee.FailedAttempts);
        Assert.Null(employee.LockedUntil);
    }

    [Fact]
    public void RegisterFailedLogin_FifthAttempt_LocksFor15Minutes()
    {
        var employee = TestData.Employee();

        for (var i = 0; i < Employee.MaxFailedAttempts; i++)
        {
            employee.RegisterFailedLogin(Now);
        }

        Assert.Equal(Now + Employee.LockoutDuration, employee.LockedUntil);
        Assert.Equal(0, employee.FailedAttempts);
    }

    [Fact]
    public void RegisterSuccessfulLogin_ResetsCounterAndLock()
    {
        var employee = TestData.Employee();
        employee.RegisterFailedLogin(Now);
        employee.LockedUntil = Now.AddMinutes(5);

        employee.RegisterSuccessfulLogin();

        Assert.Equal(0, employee.FailedAttempts);
        Assert.Null(employee.LockedUntil);
    }
}

public class PasswordHasherTests
{
    // Hash of the demo administrator from database/02_seed.sql
    private const string SeedAdminHash = "PBKDF2$100000$1iYv+An0HogIiGTPazie6A==$RgnjHGTcKYYxfWxH20pzxBNRNeq2yB7VB5nVpMEEu9k=";

    [Fact]
    public void Hash_ReturnsSchemeIterationsSaltAndHash()
    {
        var parts = PasswordHasher.Hash("Secret#123").Split('$');

        Assert.Equal(4, parts.Length);
        Assert.Equal("PBKDF2", parts[0]);
        Assert.Equal(PasswordHasher.Iterations.ToString(), parts[1]);
    }

    [Fact]
    public void Hash_DoesNotContainPassword() => Assert.DoesNotContain("Secret#123", PasswordHasher.Hash("Secret#123"));

    [Fact]
    public void Hash_SamePassword_UsesDifferentSalt() =>
        Assert.NotEqual(PasswordHasher.Hash("Secret#123"), PasswordHasher.Hash("Secret#123"));

    [Fact]
    public void Hash_Empty_Throws() => Assert.ThrowsAny<ArgumentException>(() => PasswordHasher.Hash(string.Empty));

    [Fact]
    public void Hash_Null_Throws() => Assert.ThrowsAny<ArgumentException>(() => PasswordHasher.Hash(null!));

    [Fact]
    public void Verify_CorrectPassword_ReturnsTrue() =>
        Assert.True(PasswordHasher.Verify("Secret#123", PasswordHasher.Hash("Secret#123")));

    [Fact]
    public void Verify_OtherCase_ReturnsFalse() =>
        Assert.False(PasswordHasher.Verify("secret#123", PasswordHasher.Hash("Secret#123")));

    [Fact]
    public void Verify_SeedAdministrator_ReturnsTrue() => Assert.True(PasswordHasher.Verify("Admin#2026", SeedAdminHash));

    [Fact]
    public void Verify_EmptyPassword_ReturnsFalse() => Assert.False(PasswordHasher.Verify(string.Empty, SeedAdminHash));

    [Theory]
    [InlineData("")]
    [InlineData("plain-text")]
    [InlineData("PBKDF2$x$y$z")]
    [InlineData("PBKDF2$0$AAAA$AAAA")]
    [InlineData("MD5$100000$1iYv+An0HogIiGTPazie6A==$RgnjHGTcKYYxfWxH20pzxBNRNeq2yB7VB5nVpMEEu9k=")]
    public void Verify_MalformedHash_ReturnsFalse(string stored) => Assert.False(PasswordHasher.Verify("Admin#2026", stored));
}
