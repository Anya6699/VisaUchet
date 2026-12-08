namespace VisaUchet.Infrastructure.Tests;

public class CodesAndDbTests
{
    [Fact]
    public void Codes_EveryStatus_RoundTrip()
    {
        foreach (var status in Enum.GetValues<ApplicationStatus>())
        {
            Assert.Equal(status, Codes.ToStatus(Codes.Of(status)));
        }
    }

    [Fact]
    public void Codes_UnknownVisaState_Throws() => Assert.ThrowsAny<ArgumentException>(() => Codes.ToState("EXPIRED"));

    [Fact]
    public void LikePrefix_EscapesWildcards() => Assert.Equal("A[_]B%", Db.LikePrefix("A_B"));
}

public sealed class AppSettingsTests : IDisposable
{
    private readonly string _path = Path.Combine(Path.GetTempPath(), $"visauchet-settings-{Guid.NewGuid():N}.json");

    public void Dispose() => File.Delete(_path);

    [Fact]
    public void Load_ValidFile_ReadsConnectionString()
    {
        File.WriteAllText(_path, """{ "ConnectionString": "Server=test" }""");

        Assert.Equal("Server=test", AppSettings.Load(_path).ConnectionString);
    }

    [Fact]
    public void Load_DamagedJson_ThrowsInvalidData()
    {
        File.WriteAllText(_path, "{ not json");

        Assert.Throws<InvalidDataException>(() => AppSettings.Load(_path));
    }
}

public class RepositoryTests
{
    private const string Number = "VZ-2026-000001";
    private readonly FakeDb _db = new();

    [Fact]
    public void FindByNumber_Found_ReadsApplicationAndStatus()
    {
        _db.Returns(RepositoryRows.Applications(Number), RepositoryRows.History(Number, (1, null, "REGISTERED", 0), (2, "REGISTERED", "IN_REVIEW", 1)));

        var application = new SqlApplicationRepository(_db.Factory()).FindByNumber(Number)!;

        Assert.Equal("SMITH", application.Applicant.LastName);
        Assert.Equal(ApplicationStatus.InReview, application.Status);
    }

    [Fact]
    public void Add_NewApplication_CommitsOneTransactionWithParameters()
    {
        _db.Returns(15, 1, 1);

        new SqlApplicationRepository(_db.Factory()).Add(TestApplication());

        Assert.True(Assert.Single(_db.Transactions).Committed);
        Assert.All(_db.Commands, c => Assert.DoesNotContain("SMITH", c.Text));
    }

    [Fact]
    public void SaveStatusChange_ChangedByOtherUser_ThrowsAndRollsBack()
    {
        var application = TestApplication();
        var history = application.ChangeStatus(ApplicationStatus.InReview, "consul", null, RepositoryRows.Registered);
        _db.Returns(1, 0);

        Assert.Throws<DomainException>(() => new SqlApplicationRepository(_db.Factory()).SaveStatusChange(new StatusChange(application, history, null, null)));
        Assert.True(_db.Transactions[0].RolledBack);
    }

    [Fact]
    public void FindByLogin_Unknown_ReturnsNull()
    {
        _db.Returns(RepositoryRows.Empty());

        Assert.Null(new SqlEmployeeRepository(_db.Factory()).FindByLogin("nobody"));
    }

    private static VisaApplication TestApplication()
    {
        var application = new VisaApplication
        {
            Number = Number,
            RegistrationDate = RepositoryRows.Registered,
            Applicant = new Applicant
            {
                LastName = "SMITH", FirstName = "JOHN", BirthDate = new DateOnly(1990, 5, 1), Citizenship = "GBR",
                PassportNumber = "123456789", PassportExpiry = new DateOnly(2031, 1, 1),
            },
            Requested = new VisaParameters(VisaType.C, "турызм", Multiplicity.Single, new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 14), 14),
            ControlDate = new DateOnly(2026, 11, 23),
        };
        application.Register("operator");
        return application;
    }
}
