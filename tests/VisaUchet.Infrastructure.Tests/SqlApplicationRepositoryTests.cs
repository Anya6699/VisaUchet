namespace VisaUchet.Infrastructure.Tests;

public class SqlApplicationRepositoryTests
{
    private const string Number = "VZ-2026-000001";
    private readonly FakeDb _db = new();
    private readonly SqlApplicationRepository _repository;

    public SqlApplicationRepositoryTests() => _repository = new SqlApplicationRepository(_db.Factory());

    [Fact]
    public void Constructor_NullFactory_Throws() => Assert.Throws<ArgumentNullException>(() => new SqlApplicationRepository(null!));

    [Fact]
    public void FindByNumber_Found_MapsApplicationApplicantAndHistory()
    {
        _db.Returns(RepositoryRows.Applications(Number), RepositoryRows.History(Number, (2, "REGISTERED", "IN_REVIEW", 2), (1, null, "REGISTERED", 0)));

        var application = _repository.FindByNumber(Number)!;

        Assert.Equal(Number, application.Number);
        Assert.Equal("SMITH", application.Applicant.LastName);
        Assert.Equal(7, application.Applicant.Id);
        Assert.Equal(new DateOnly(2026, 12, 14), application.Requested.ValidTo);
        Assert.True(application.IsUrgent);
        Assert.Equal(ApplicationStatus.InReview, application.Status);
        Assert.Null(application.History[0].OldStatus);
        Assert.Equal(Number, _db.Commands[0]["@number"]);
    }

    [Fact]
    public void FindByNumber_NotFound_ReturnsNullWithoutHistoryQuery()
    {
        _db.Returns(RepositoryRows.Empty());

        Assert.Null(_repository.FindByNumber("VZ-2026-999999"));
        Assert.Single(_db.Commands);
    }

    [Fact]
    public void FindByNumber_ClosesConnection()
    {
        _db.Returns(RepositoryRows.Empty());

        _repository.FindByNumber(Number);

        Assert.True(_db.Connections[0].WasClosed);
    }

    [Fact]
    public void FindRegistered_LoadsHistoryOfEachApplication()
    {
        _db.Returns(RepositoryRows.Applications(Number, "VZ-2026-000002"), RepositoryRows.History(Number, (1, null, "REGISTERED", 0), (2, "REGISTERED", "IN_REVIEW", 1)));

        var applications = _repository.FindRegistered(new DateOnly(2026, 11, 1), new DateOnly(2026, 11, 30));

        Assert.Equal(2, applications.Count);
        Assert.Equal(ApplicationStatus.InReview, applications[0].Status);
        Assert.Empty(applications[1].History);
        Assert.Equal(new DateTime(2026, 11, 1), _db.Commands[1]["@from"]);
    }

    [Fact]
    public void Search_MapsSummaryAndEscapesPrefix()
    {
        _db.Returns(FakeDb.Table(["Application_Number", "Registration_Date", "Last_Name", "First_Name", "Passport_Number", "Status_Code", "Control_Date"],
            [Number, RepositoryRows.Registered, "SMITH", "JOHN", "123456789", "ISSUED", new DateTime(2026, 11, 18)]));

        var summary = Assert.Single(_repository.Search("SM_", 100));

        Assert.Equal("SMITH JOHN", summary.ApplicantName);
        Assert.Equal(ApplicationStatus.Issued, summary.Status);
        Assert.Equal("SM[_]%", _db.Commands[0]["@prefix"]);
        Assert.Equal(100, _db.Commands[0]["@limit"]);
    }

    [Fact]
    public void FindApplicant_Found_MapsApplicant()
    {
        _db.Returns(FakeDb.Table(["Applicant_Id", "Last_Name", "First_Name", "Birth_Date", "Sex", "Citizenship", "Passport_Number", "Passport_Expiry"],
            [3, "SMITH", "JOHN", new DateTime(1990, 5, 1), "M", "GBR", "123456789", new DateTime(2031, 1, 1)]));

        var applicant = _repository.FindApplicant(" SMITH ", "JOHN", new DateOnly(1990, 5, 1), "GBR")!;

        Assert.Equal(3, applicant.Id);
        Assert.Equal("SMITH", _db.Commands[0]["@last"]);
    }

    [Fact]
    public void FindApplicant_NotFound_ReturnsNull()
    {
        _db.Returns(RepositoryRows.Empty());

        Assert.Null(_repository.FindApplicant("NOBODY", "X", new DateOnly(1990, 1, 1), "GBR"));
    }

    [Fact]
    public void CountApplications_ReturnsScalar()
    {
        _db.Returns(4);

        Assert.Equal(4, _repository.CountApplications(7));
        Assert.Equal(7, _db.Commands[0]["@id"]);
    }

    [Fact]
    public void LastSequenceNumber_UsesYearPrefix()
    {
        _db.Returns(12);

        Assert.Equal(12, _repository.LastSequenceNumber(2026));
        Assert.Equal("VZ-2026-%", _db.Commands[0]["@prefix"]);
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(0, false)]
    public void VisaNumberExists_ByCount(int count, bool expected)
    {
        _db.Returns(count);

        Assert.Equal(expected, _repository.VisaNumberExists("BLR0000101"));
    }

    [Fact]
    public void Add_NewApplicant_InsertsAllInOneCommittedTransaction()
    {
        var application = TestApplication(applicantId: 0);
        _db.Returns(15, 1, 1);

        _repository.Add(application);

        Assert.Equal(15, application.Applicant.Id);
        Assert.Equal(3, _db.Commands.Count);
        Assert.All(_db.Commands, c => Assert.True(c.InTransaction));
        Assert.Equal(15, _db.Commands[1]["@applicant"]);
        Assert.Equal("REGISTERED", _db.Commands[1]["@status"]);
        Assert.True(Assert.Single(_db.Transactions).Committed);
    }

    [Fact]
    public void Add_ExistingApplicant_UpdatesPassport()
    {
        _db.Returns(1, 1, 1);

        _repository.Add(TestApplication(applicantId: 9));

        Assert.StartsWith("UPDATE Applicant", _db.Commands[0].Text);
        Assert.Equal(9, _db.Commands[0]["@id"]);
    }

    [Fact]
    public void Add_Null_Throws() => Assert.Throws<ArgumentNullException>(() => _repository.Add(null!));

    [Fact]
    public void Add_DatabaseError_RollsBack()
    {
        _db.Returns(15);

        Assert.Throws<InvalidOperationException>(() => _repository.Add(TestApplication(0)));
        Assert.True(_db.Transactions[0].RolledBack);
    }

    [Fact]
    public void SaveStatusChange_IssueVisa_InsertsHistoryStatusAndVisa()
    {
        var change = IssueChange();
        _db.Returns(1, 1, 1);

        _repository.SaveStatusChange(change);

        Assert.Equal(3, _db.Commands.Count);
        Assert.Equal("IN_REVIEW", _db.Commands[1]["@old"]);
        Assert.Equal("ISSUED", _db.Commands[1]["@new"]);
        Assert.Equal("BLR0000101", _db.Commands[2]["@number"]);
        Assert.Equal("VALID", _db.Commands[2]["@state"]);
        Assert.True(_db.Transactions[0].Committed);
    }

    [Fact]
    public void SaveStatusChange_StatusChangedByOtherUser_ThrowsAndRollsBack()
    {
        _db.Returns(1, 0);

        Assert.Throws<DomainException>(() => _repository.SaveStatusChange(IssueChange()));
        Assert.False(_db.Transactions[0].Committed);
        Assert.True(_db.Transactions[0].RolledBack);
    }

    [Fact]
    public void SaveStatusChange_CancelVisa_UpdatesJournal()
    {
        var application = TestApplication(1);
        application.ChangeStatus(ApplicationStatus.InReview, "consul", null, RepositoryRows.Registered);
        var issued = application.ChangeStatus(ApplicationStatus.Issued, "consul", null, RepositoryRows.Registered);
        var history = application.ChangeStatus(ApplicationStatus.Cancelled, "consul", "Подложные документы", RepositoryRows.Registered.AddDays(1));
        var visa = Visa();
        visa.Cancel("Подложные документы", new DateOnly(2026, 11, 21));
        _db.Returns(1, 1, 1);

        _repository.SaveStatusChange(new StatusChange(application, history, null, visa));

        Assert.Equal("CANCELLED", _db.Commands[2]["@state"]);
        Assert.Equal(new DateTime(2026, 11, 21), _db.Commands[2]["@date"]);
        Assert.Equal("Подложные документы", _db.Commands[2]["@reason"]);
        Assert.NotNull(issued);
    }

    [Fact]
    public void SaveStatusChange_Null_Throws() => Assert.Throws<ArgumentNullException>(() => _repository.SaveStatusChange(null!));

    [Fact]
    public void FindVisaByApplication_Valid_MapsRecord()
    {
        _db.Returns(RepositoryRows.Visa());

        var visa = _repository.FindVisaByApplication(Number)!;

        Assert.Equal("BLR0000101", visa.VisaNumber);
        Assert.Equal(Multiplicity.Double, visa.Parameters.Multiplicity);
        Assert.Equal(60m, visa.Fee);
        Assert.Equal(VisaState.Valid, visa.State);
    }

    [Fact]
    public void FindVisaByApplication_Cancelled_RestoresCancellation()
    {
        _db.Returns(RepositoryRows.Visa("CANCELLED", new DateTime(2026, 11, 25), "Ошибка"));

        var visa = _repository.FindVisaByApplication(Number)!;

        Assert.Equal(VisaState.Cancelled, visa.State);
        Assert.Equal(new DateOnly(2026, 11, 25), visa.CancelDate);
    }

    [Fact]
    public void FindVisaByApplication_NotFound_ReturnsNull()
    {
        _db.Returns(RepositoryRows.Empty());

        Assert.Null(_repository.FindVisaByApplication(Number));
    }

    [Fact]
    public void FindIssued_ApplicationDeleted_KeepsRecordWithoutNumber()
    {
        _db.Returns(RepositoryRows.Visa(application: null));

        var visa = Assert.Single(_repository.FindIssued(new DateOnly(2026, 11, 1), new DateOnly(2026, 11, 30)));

        Assert.Null(visa.ApplicationNumber);
        Assert.Equal(new DateTime(2026, 11, 30), _db.Commands[0]["@to"]);
    }

    [Fact]
    public void PurgeExpired_PassesCutoffsAndPendingStatuses()
    {
        _db.Returns(2, 5);

        var result = _repository.PurgeExpired(new DateTime(2025, 11, 16), new DateOnly(2024, 11, 16));

        Assert.Equal(new RetentionResult(2, 5), result);
        Assert.Equal("REGISTERED", _db.Commands[0]["@s1"]);
        Assert.Equal("ON_APPROVAL", _db.Commands[0]["@s4"]);
        Assert.Equal(new DateTime(2024, 11, 16), _db.Commands[1]["@cutoff"]);
        Assert.True(_db.Transactions[0].Committed);
    }

    [Fact]
    public void AllCommands_ContainNoStringLiterals()
    {
        _db.Returns(15, 1, 1, 1, 1, 1);
        _repository.Add(TestApplication(0));
        _repository.SaveStatusChange(IssueChange());

        Assert.All(_db.Commands, c => Assert.DoesNotContain("'", c.Text));
        Assert.All(_db.Commands, c => Assert.DoesNotContain("SMITH", c.Text));
    }

    private static VisaApplication TestApplication(int applicantId)
    {
        var application = new VisaApplication
        {
            Number = Number,
            RegistrationDate = RepositoryRows.Registered,
            Applicant = new Applicant
            {
                Id = applicantId, LastName = "SMITH", FirstName = "JOHN", BirthDate = new DateOnly(1990, 5, 1), Citizenship = "GBR",
                PassportNumber = "123456789", PassportExpiry = new DateOnly(2031, 1, 1),
            },
            Requested = new VisaParameters(VisaType.C, "турызм", Multiplicity.Double, new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 14), 14),
            ControlDate = new DateOnly(2026, 11, 23),
        };
        application.Register("operator");
        return application;
    }

    private static IssuedVisa Visa() => new()
    {
        VisaNumber = "BLR0000101", ApplicationNumber = Number, IssueDate = new DateOnly(2026, 11, 20), HolderName = "SMITH JOHN",
        HolderCitizenship = "GBR", Parameters = new VisaParameters(VisaType.C, "турызм", Multiplicity.Double, new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 10), 10),
        Fee = 60m, Currency = "EUR", IssuedBy = "consul",
    };

    private static StatusChange IssueChange()
    {
        var application = TestApplication(1);
        application.ChangeStatus(ApplicationStatus.InReview, "consul", null, RepositoryRows.Registered);
        var history = application.ChangeStatus(ApplicationStatus.Issued, "consul", null, RepositoryRows.Registered.AddDays(1));
        return new StatusChange(application, history, Visa(), null);
    }
}
