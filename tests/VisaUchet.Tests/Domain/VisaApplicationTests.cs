namespace VisaUchet.Tests.Domain;

public class VisaApplicationTests
{
    private static readonly DateTime Later = FixedClock.Monday.AddHours(2);

    [Fact]
    public void Constructor_NewApplication_IsRegisteredWithoutHistory()
    {
        var application = new VisaApplication { Number = "VZ-2026-000009", Applicant = TestData.Applicant(), Requested = TestData.Input().ToParameters() };

        Assert.Equal(ApplicationStatus.Registered, application.Status);
        Assert.Empty(application.History);
    }

    [Fact]
    public void Register_CreatesFirstHistoryRecord()
    {
        var record = Assert.Single(TestData.Application().History);

        Assert.Null(record.OldStatus);
        Assert.Equal(ApplicationStatus.Registered, record.NewStatus);
        Assert.Equal(TestData.Operator, record.EmployeeLogin);
    }

    [Fact]
    public void Register_Twice_Throws() =>
        Assert.Throws<DomainException>(() => TestData.Application().Register(TestData.Operator));

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    public void Register_EmptyLogin_Throws(string login)
    {
        var application = new VisaApplication { Number = "VZ-2026-000009", Applicant = TestData.Applicant(), Requested = TestData.Input().ToParameters() };

        Assert.ThrowsAny<ArgumentException>(() => application.Register(login));
    }

    [Fact]
    public void ChangeStatus_Allowed_AppendsHistory()
    {
        var application = TestData.Application();

        var record = application.ChangeStatus(ApplicationStatus.InReview, TestData.Consul, null, Later);

        Assert.Equal(ApplicationStatus.Registered, record.OldStatus);
        Assert.Equal(ApplicationStatus.InReview, application.Status);
        Assert.Equal(Later, record.ChangedAt);
        Assert.Equal(2, application.History.Count);
    }

    [Fact]
    public void ChangeStatus_Forbidden_ThrowsAndKeepsStatus()
    {
        var application = TestData.Application();

        Assert.Throws<DomainException>(() => application.ChangeStatus(ApplicationStatus.Issued, TestData.Consul, null, Later));
        Assert.Equal(ApplicationStatus.Registered, application.Status);
        Assert.Single(application.History);
    }

    [Fact]
    public void ChangeStatus_ReturnWithoutComment_ThrowsCommentError()
    {
        var error = Assert.Throws<DomainException>(() => TestData.Application().ChangeStatus(ApplicationStatus.Returned, TestData.Operator, " ", Later));

        Assert.Equal(CommentRules.Field, error.Errors[0].Field);
    }

    [Fact]
    public void ChangeStatus_CommentIsTrimmed()
    {
        var record = TestData.Application().ChangeStatus(ApplicationStatus.InReview, TestData.Consul, "  Принята  ", Later);

        Assert.Equal("Принята", record.Comment);
    }

    [Fact]
    public void ChangeStatus_BlankComment_StoredAsNull() =>
        Assert.Null(TestData.Application().ChangeStatus(ApplicationStatus.InReview, TestData.Consul, "   ", Later).Comment);

    [Fact]
    public void ChangeStatus_EmptyLogin_Throws() =>
        Assert.ThrowsAny<ArgumentException>(() => TestData.Application().ChangeStatus(ApplicationStatus.InReview, " ", null, Later));

    [Theory]
    [InlineData(ApplicationStatus.InReview, true)]
    [InlineData(ApplicationStatus.Issued, false)]
    public void CanMoveTo_FromRegistered(ApplicationStatus to, bool expected) =>
        Assert.Equal(expected, TestData.Application().CanMoveTo(to));

    [Fact]
    public void LoadHistory_UnorderedRecords_SortsAndTakesLastStatus()
    {
        var application = new VisaApplication { Number = "VZ-2026-000001", Applicant = TestData.Applicant(), Requested = TestData.Input().ToParameters() };
        var records = TestData.Application(ApplicationStatus.Refused).History.Reverse().ToList();

        application.LoadHistory(records);

        Assert.Equal(ApplicationStatus.Refused, application.Status);
        Assert.Null(application.History[0].OldStatus);
    }

    [Fact]
    public void LoadHistory_Empty_ClearsHistoryAndKeepsStatus()
    {
        var application = TestData.Application(ApplicationStatus.InReview);

        application.LoadHistory([]);

        Assert.Empty(application.History);
        Assert.Equal(ApplicationStatus.InReview, application.Status);
    }

    [Fact]
    public void IsOverdue_PendingAfterControlDate_ReturnsTrue()
    {
        var application = TestData.Application(ApplicationStatus.InReview);

        Assert.False(application.IsOverdue(application.ControlDate));
        Assert.True(application.IsOverdue(application.ControlDate.AddDays(1)));
    }

    [Fact]
    public void IsOverdue_DecisionMade_ReturnsFalse() =>
        Assert.False(TestData.Application(ApplicationStatus.Refused).IsOverdue(TestData.Today.AddYears(1)));

    [Fact]
    public void DecisionDate_NoDecision_ReturnsNull() => Assert.Null(TestData.Application(ApplicationStatus.InReview).DecisionDate());

    [Fact]
    public void DecisionDate_IssuedThenCancelled_ReturnsIssueTime()
    {
        var application = TestData.Application(ApplicationStatus.Cancelled);

        Assert.Equal(application.History.First(h => h.NewStatus == ApplicationStatus.Issued).ChangedAt, application.DecisionDate());
    }
}

public class IssuedVisaTests
{
    [Fact]
    public void Constructor_NewRecord_IsValid()
    {
        var visa = TestData.IssuedVisa();

        Assert.Equal(VisaState.Valid, visa.State);
        Assert.Null(visa.CancelDate);
        Assert.Null(visa.CancelReason);
    }

    [Fact]
    public void Cancel_ValidVisa_MarksCancelled()
    {
        var visa = TestData.IssuedVisa();

        visa.Cancel("Подложные документы", TestData.Today.AddDays(3));

        Assert.Equal(VisaState.Cancelled, visa.State);
        Assert.Equal(TestData.Today.AddDays(3), visa.CancelDate);
        Assert.Equal("Подложные документы", visa.CancelReason);
    }

    [Fact]
    public void Cancel_Twice_Throws()
    {
        var visa = TestData.IssuedVisa();
        visa.Cancel("Ошибка в данных", TestData.Today);

        Assert.Throws<DomainException>(() => visa.Cancel("Повторно", TestData.Today));
    }

    [Fact]
    public void Cancel_BeforeIssueDate_Throws() =>
        Assert.Throws<DomainException>(() => TestData.IssuedVisa().Cancel("Ошибка в данных", TestData.Today.AddDays(-1)));

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    public void Cancel_EmptyReason_Throws(string reason) =>
        Assert.ThrowsAny<ArgumentException>(() => TestData.IssuedVisa().Cancel(reason, TestData.Today));

    [Fact]
    public void LoadCancellation_RestoresStoredState()
    {
        var visa = TestData.IssuedVisa();

        visa.LoadCancellation(TestData.Today, "Из базы");

        Assert.Equal(VisaState.Cancelled, visa.State);
        Assert.Equal("Из базы", visa.CancelReason);
    }
}
