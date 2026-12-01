namespace VisaUchet.Infrastructure.Tests;

public class SqlEmployeeRepositoryTests
{
    private static readonly string[] Columns = ["Login", "Full_Name", "Role_Code", "Password_Hash", "Is_Blocked", "Failed_Attempts", "Locked_Until"];
    private readonly FakeDb _db = new();
    private readonly SqlEmployeeRepository _repository;

    public SqlEmployeeRepositoryTests() => _repository = new SqlEmployeeRepository(_db.Factory());

    private static Employee Employee() => new()
    {
        Login = "head", FullName = "Сидорова С. С.", Role = Role.Head, PasswordHash = "PBKDF2$1$AA==$AA==",
        FailedAttempts = 2, LockedUntil = null,
    };

    [Fact]
    public void Constructor_NullFactory_Throws() => Assert.Throws<ArgumentNullException>(() => new SqlEmployeeRepository(null!));

    [Fact]
    public void FindByLogin_Found_MapsEmployee()
    {
        _db.Returns(FakeDb.Table(Columns, ["head      ", "Сидорова С. С.", "HEAD", "hash", false, 2, new DateTime(2026, 11, 16, 10, 15, 0)]));

        var employee = _repository.FindByLogin("head")!;

        Assert.Equal("head", employee.Login);
        Assert.Equal(Role.Head, employee.Role);
        Assert.Equal(2, employee.FailedAttempts);
        Assert.Equal(new DateTime(2026, 11, 16, 10, 15, 0), employee.LockedUntil);
        Assert.Equal("head", _db.Commands[0]["@login"]);
    }

    [Fact]
    public void FindByLogin_NotLocked_LockedUntilIsNull()
    {
        _db.Returns(FakeDb.Table(Columns, ["head", "С", "HEAD", "hash", true, 0, null]));

        var employee = _repository.FindByLogin("head")!;

        Assert.Null(employee.LockedUntil);
        Assert.True(employee.IsBlocked);
    }

    [Fact]
    public void FindByLogin_NotFound_ReturnsNull()
    {
        _db.Returns(RepositoryRows.Empty());

        Assert.Null(_repository.FindByLogin("nobody"));
    }

    [Fact]
    public void All_ReturnsEveryRowWithoutParameters()
    {
        _db.Returns(FakeDb.Table(Columns, ["admin", "А", "ADMIN", "h", false, 0, null], ["head", "С", "HEAD", "h", false, 0, null]));

        Assert.Equal(2, _repository.All().Count);
        Assert.Empty(_db.Commands[0].Parameters);
    }

    [Fact]
    public void Add_PassesAllFields()
    {
        _db.Returns(1);

        _repository.Add(Employee());

        var command = _db.Commands[0];
        Assert.StartsWith("INSERT INTO Employee", command.Text);
        Assert.Equal("HEAD", command["@role"]);
        Assert.Equal(2, command["@failed"]);
        Assert.Null(command["@locked"]);
    }

    [Fact]
    public void Update_UsesLoginAsKey()
    {
        _db.Returns(1);

        _repository.Update(Employee());

        Assert.Contains("WHERE Login = @login", _db.Commands[0].Text);
        Assert.Equal("head", _db.Commands[0]["@login"]);
    }

    [Fact]
    public void Add_Null_Throws() => Assert.Throws<ArgumentNullException>(() => _repository.Add(null!));

    [Fact]
    public void Update_Null_Throws() => Assert.Throws<ArgumentNullException>(() => _repository.Update(null!));
}

public class SqlHolidayRepositoryTests
{
    [Fact]
    public void Constructor_NullFactory_Throws() => Assert.Throws<ArgumentNullException>(() => new SqlHolidayRepository(null!));

    [Fact]
    public void All_ReturnsDates()
    {
        var db = new FakeDb().Returns(FakeDb.Table(["Holiday_Date"], [new DateTime(2027, 1, 1)], [new DateTime(2027, 1, 7)]));

        var holidays = new SqlHolidayRepository(db.Factory()).All();

        Assert.Equal(new[] { new DateOnly(2027, 1, 1), new DateOnly(2027, 1, 7) }, holidays);
    }

    [Fact]
    public void All_NoHolidays_ReturnsEmpty()
    {
        var db = new FakeDb().Returns(RepositoryRows.Empty());

        Assert.Empty(new SqlHolidayRepository(db.Factory()).All());
    }
}
