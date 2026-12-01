using VisaUchet.Application;

namespace VisaUchet.Tests.Application;

public class ApplicationServiceTests
{
    private readonly InMemoryApplicationRepository _repository = new();
    private readonly FixedClock _clock = new();
    private readonly MemoryLog _log = new();
    private readonly ApplicationService _service;

    public ApplicationServiceTests() =>
        _service = new ApplicationService(_repository, StatusRules.Default, new ControlDateCalculator([]), _clock, _log);

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void Constructor_NullDependency_Throws(int nullIndex) => Assert.Throws<ArgumentNullException>(() => new ApplicationService(
        nullIndex == 0 ? null! : _repository,
        nullIndex == 1 ? null! : StatusRules.Default,
        nullIndex == 2 ? null! : new ControlDateCalculator([]),
        nullIndex == 3 ? null! : _clock,
        nullIndex == 4 ? null! : _log));

    [Fact]
    public void Register_ValidInput_AssignsNumberAndControlDate()
    {
        var result = _service.Register(TestData.Input(urgent: true), TestData.Operator, null);

        Assert.Equal("VZ-2026-000001", result.Number);
        Assert.Equal(new DateOnly(2026, 11, 18), result.ControlDate);
        Assert.Equal(ApplicationStatus.Registered, _repository.Applications[0].Status);
    }

    [Fact]
    public void Register_ContinuesYearSequence()
    {
        _repository.SequenceStart = 41;

        Assert.Equal("VZ-2026-000042", _service.Register(TestData.Input(), TestData.Operator, null).Number);
    }

    [Fact]
    public void Register_LowerCaseNames_StoredInUpperCase()
    {
        _service.Register(TestData.Input() with { LastName = "smith", FirstName = "john", PassportNumber = "ab12345" }, TestData.Operator, null);

        var applicant = _repository.Applications[0].Applicant;
        Assert.Equal("SMITH JOHN", applicant.FullName());
        Assert.Equal("AB12345", applicant.PassportNumber);
    }

    [Fact]
    public void Register_WritesNumberToLogWithoutPersonalData()
    {
        var number = _service.Register(TestData.Input(), TestData.Operator, null).Number;

        Assert.Contains(_log.Messages, m => m.Contains(number));
        Assert.DoesNotContain(_log.Messages, m => m.Contains("SMITH") || m.Contains("123456789"));
    }

    [Fact]
    public void Register_InvalidInput_SavesNothing()
    {
        Assert.Throws<DomainException>(() => _service.Register(TestData.Input() with { FirstName = "" }, TestData.Operator, null));
        Assert.Empty(_repository.Applications);
    }

    [Fact]
    public void Register_NullInput_Throws() => Assert.Throws<ArgumentNullException>(() => _service.Register(null!, TestData.Operator, null));

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    public void Register_EmptyLogin_Throws(string login) =>
        Assert.ThrowsAny<ArgumentException>(() => _service.Register(TestData.Input(), login, null));

    [Fact]
    public void FindExistingApplicant_NoMatch_ReturnsNull() => Assert.Null(_service.FindExistingApplicant(TestData.Input()));

    [Fact]
    public void FindExistingApplicant_Null_Throws() => Assert.Throws<ArgumentNullException>(() => _service.FindExistingApplicant(null!));

    [Fact]
    public void FindExistingApplicant_Match_ReturnsApplicantAndCount()
    {
        _service.Register(TestData.Input(), TestData.Operator, null);

        var match = _service.FindExistingApplicant(TestData.Input());

        Assert.NotNull(match);
        Assert.Equal(1, match!.PreviousApplications);
    }

    [Fact]
    public void Register_ExistingApplicant_ReusesApplicantAndUpdatesPassport()
    {
        _service.Register(TestData.Input(), TestData.Operator, null);
        var input = TestData.Input() with { PassportNumber = "NEW12345" };
        var match = _service.FindExistingApplicant(input)!;

        _service.Register(input, TestData.Operator, match.Applicant.Id);

        Assert.Same(_repository.Applications[0].Applicant, _repository.Applications[1].Applicant);
        Assert.Equal("NEW12345", _repository.Applications[1].Applicant.PassportNumber);
        Assert.Equal(1, _service.GetCard("VZ-2026-000002").PreviousApplications);
    }

    [Fact]
    public void Register_ExistingApplicantIdDoesNotMatch_Throws()
    {
        _service.Register(TestData.Input(), TestData.Operator, null);

        Assert.Throws<DomainException>(() => _service.Register(TestData.Input(), TestData.Operator, 99));
        Assert.Single(_repository.Applications);
    }

    [Fact]
    public void Register_ExistingApplicantNotFound_Throws() =>
        Assert.Throws<DomainException>(() => _service.Register(TestData.Input(), TestData.Operator, 1));

    [Fact]
    public void ChangeStatus_Allowed_SavesHistory()
    {
        var number = Registered();

        _service.ChangeStatus(new StatusChangeRequest(number, ApplicationStatus.InReview, null, null), TestData.Consul);

        var change = Assert.Single(_repository.Changes);
        Assert.Equal(ApplicationStatus.InReview, change.History.NewStatus);
        Assert.Null(change.NewVisa);
    }

    [Fact]
    public void ChangeStatus_Forbidden_SavesNothing()
    {
        var number = Registered();

        Assert.Throws<DomainException>(() => _service.ChangeStatus(new StatusChangeRequest(number, ApplicationStatus.Refused, null, null), TestData.Consul));
        Assert.Empty(_repository.Changes);
    }

    [Fact]
    public void ChangeStatus_NullRequest_Throws() => Assert.Throws<ArgumentNullException>(() => _service.ChangeStatus(null!, TestData.Consul));

    [Fact]
    public void ChangeStatus_UnknownApplication_Throws() =>
        Assert.Throws<DomainException>(() => _service.ChangeStatus(new StatusChangeRequest("VZ-2026-999999", ApplicationStatus.InReview, null, null), TestData.Consul));

    [Fact]
    public void ChangeStatus_IssueVisa_CreatesJournalRecord()
    {
        var number = Registered(ApplicationStatus.InReview);

        _service.ChangeStatus(new StatusChangeRequest(number, ApplicationStatus.Issued, null, TestData.Visa(Requested())), TestData.Consul);

        var visa = Assert.Single(_repository.Visas);
        Assert.Equal(number, visa.ApplicationNumber);
        Assert.Equal(ApplicationStatus.Issued, _repository.Applications[0].Status);
    }

    [Fact]
    public void ChangeStatus_IssueWithoutVisaData_Throws()
    {
        var number = Registered(ApplicationStatus.InReview);

        Assert.Throws<DomainException>(() => _service.ChangeStatus(new StatusChangeRequest(number, ApplicationStatus.Issued, null, null), TestData.Consul));
        Assert.Empty(_repository.Visas);
    }

    [Fact]
    public void ChangeStatus_CancelVisa_MarksJournalRecordCancelled()
    {
        var number = Registered(ApplicationStatus.InReview);
        _service.IssueVisa(number, TestData.Visa(Requested()), TestData.Consul, null);

        _service.ChangeStatus(new StatusChangeRequest(number, ApplicationStatus.Cancelled, "Подложные документы", null), TestData.Consul);

        Assert.Equal(VisaState.Cancelled, _repository.Visas[0].State);
        Assert.Equal("Подложные документы", _repository.Visas[0].CancelReason);
        Assert.Same(_repository.Visas[0], _repository.Changes[^1].CancelledVisa);
    }

    [Fact]
    public void IssueVisa_SetsHolderIssueDateAndEmployee()
    {
        var number = Registered(ApplicationStatus.InReview);
        _clock.Now = FixedClock.Monday.AddDays(2);

        var visa = _service.IssueVisa(number, TestData.Visa(Requested()), TestData.Consul, null);

        Assert.Equal("SMITH JOHN", visa.HolderName);
        Assert.Equal(TestData.Today.AddDays(2), visa.IssueDate);
        Assert.Equal(TestData.Consul, visa.IssuedBy);
        Assert.Equal(Requested().Category, visa.Parameters.Category);
    }

    [Fact]
    public void IssueVisa_ReducedStay_StoresIssuedValues()
    {
        var number = Registered(ApplicationStatus.InReview);

        var visa = _service.IssueVisa(number, TestData.Visa(Requested()) with { StayDays = 5 }, TestData.Consul, null);

        Assert.Equal(5, visa.Parameters.StayDays);
    }

    [Fact]
    public void IssueVisa_FromRegistered_Throws() =>
        Assert.Throws<DomainException>(() => _service.IssueVisa(Registered(), TestData.Visa(Requested()), TestData.Consul, null));

    [Fact]
    public void IssueVisa_UsedBlankNumber_Throws()
    {
        var first = Registered(ApplicationStatus.InReview);
        _service.IssueVisa(first, TestData.Visa(Requested()), TestData.Consul, null);
        var second = Registered(ApplicationStatus.InReview);

        var error = Assert.Throws<DomainException>(() => _service.IssueVisa(second, TestData.Visa(Requested()), TestData.Consul, null));
        Assert.Contains(error.Errors, e => e.Field == Fields.VisaNumber);
    }

    [Fact]
    public void IssueVisa_NullVisa_Throws() =>
        Assert.Throws<ArgumentNullException>(() => _service.IssueVisa(Registered(), null!, TestData.Consul, null));

    [Fact]
    public void ChangeStatus_CancelWithoutJournalRecord_Throws()
    {
        var number = Registered(ApplicationStatus.InReview);
        _repository.Applications[0].ChangeStatus(ApplicationStatus.Issued, TestData.Consul, null, FixedClock.Monday);

        Assert.Throws<DomainException>(() => _service.ChangeStatus(new StatusChangeRequest(number, ApplicationStatus.Cancelled, TestData.LongComment, null), TestData.Consul));
    }

    [Fact]
    public void GetCard_ReturnsAllowedStatusesAndVisa()
    {
        var number = Registered(ApplicationStatus.InReview);
        _service.IssueVisa(number, TestData.Visa(Requested()), TestData.Consul, null);

        var card = _service.GetCard(number);

        Assert.Equal(new[] { ApplicationStatus.Cancelled }, card.AllowedStatuses);
        Assert.NotNull(card.Visa);
        Assert.Equal(0, card.PreviousApplications);
    }

    [Fact]
    public void GetCard_AfterControlDate_IsOverdue()
    {
        var number = Registered(ApplicationStatus.InReview);
        _clock.Now = FixedClock.Monday.AddDays(30);

        Assert.True(_service.GetCard(number).IsOverdue);
    }

    [Fact]
    public void GetCard_NumberWithSpaces_IsFound() => Assert.NotNull(_service.GetCard($"  {Registered()} "));

    [Fact]
    public void GetCard_UnknownNumber_Throws() => Assert.Throws<DomainException>(() => _service.GetCard("VZ-2026-999999"));

    [Fact]
    public void Search_EmptyText_ReturnsAllApplications()
    {
        Registered();
        Registered();

        Assert.Equal(2, _service.Search("  ").Count);
        Assert.Equal(2, _service.Search(null!).Count);
    }

    [Fact]
    public void Search_ByLastName_FindsApplication()
    {
        Registered();

        Assert.Single(_service.Search(" SMI "));
        Assert.Empty(_service.Search("ZZZ"));
    }

    private VisaParameters Requested() => _repository.Applications[^1].Requested;

    private string Registered(ApplicationStatus status = ApplicationStatus.Registered)
    {
        var number = _service.Register(TestData.Input(), TestData.Operator, null).Number;
        if (status != ApplicationStatus.Registered)
        {
            _service.ChangeStatus(new StatusChangeRequest(number, status, null, null), TestData.Consul);
        }

        return number;
    }
}
