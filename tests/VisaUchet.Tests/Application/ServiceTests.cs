using VisaUchet.Application;

namespace VisaUchet.Tests.Application;

public class ApplicationServiceTests
{
    private readonly InMemoryApplicationRepository _repository = new();
    private readonly FixedClock _clock = new();
    private readonly ApplicationService _service;

    public ApplicationServiceTests() =>
        _service = new ApplicationService(_repository, StatusRules.Default, new ControlDateCalculator([]), _clock, new MemoryLog());

    [Fact]
    public void Register_ValidInput_AssignsNumberAndControlDate()
    {
        var result = _service.Register(TestData.Input(urgent: true), TestData.Operator, null);

        Assert.Equal("VZ-2026-000001", result.Number);
        Assert.Equal(new DateOnly(2026, 11, 18), result.ControlDate);
    }

    [Fact]
    public void Register_InvalidInput_SavesNothing()
    {
        Assert.Throws<DomainException>(() => _service.Register(TestData.Input() with { FirstName = "" }, TestData.Operator, null));
        Assert.Empty(_repository.Applications);
    }

    [Fact]
    public void ChangeStatus_IssueVisa_AddsJournalRecord()
    {
        var number = InReview();

        _service.ChangeStatus(new StatusChangeRequest(number, ApplicationStatus.Issued, null, TestData.Visa(_repository.Applications[0].Requested)), TestData.Consul);

        Assert.Equal(number, Assert.Single(_repository.Visas).ApplicationNumber);
    }

    [Fact]
    public void IssueVisa_UsedBlankNumber_Throws()
    {
        _service.IssueVisa(InReview(), TestData.Visa(_repository.Applications[0].Requested), TestData.Consul, null);

        Assert.Throws<DomainException>(() => _service.IssueVisa(InReview(), TestData.Visa(_repository.Applications[1].Requested), TestData.Consul, null));
    }

    [Fact]
    public void ChangeStatus_CancelVisa_MarksJournalRecordCancelled()
    {
        var number = InReview();
        _service.IssueVisa(number, TestData.Visa(_repository.Applications[0].Requested), TestData.Consul, null);

        _service.ChangeStatus(new StatusChangeRequest(number, ApplicationStatus.Cancelled, "Подложные документы", null), TestData.Consul);

        Assert.Equal(VisaState.Cancelled, _repository.Visas[0].State);
    }

    [Fact]
    public void GetCard_AfterControlDate_IsOverdue()
    {
        var number = InReview();
        _clock.Now = FixedClock.Monday.AddDays(30);

        var card = _service.GetCard(number);

        Assert.True(card.IsOverdue);
        Assert.Equal(number, card.Application.Number);
    }

    private string InReview()
    {
        var number = _service.Register(TestData.Input(), TestData.Operator, null).Number;
        _service.ChangeStatus(new StatusChangeRequest(number, ApplicationStatus.InReview, null, null), TestData.Consul);
        return number;
    }
}

public class JournalAndReportTests
{
    [Fact]
    public void Journal_TotalFee_SumsByCurrency()
    {
        var journal = new VisaJournal(VisaJournalService.DefaultFilter(TestData.Today),
            [TestData.IssuedVisa(fee: 60m), TestData.IssuedVisa("BLR0000002", 70m), TestData.IssuedVisa("BLR0000003", 100m, "USD")]);

        Assert.Equal(130m, journal.TotalFee("EUR"));
    }

    [Fact]
    public void Report_RefusalRate_OneOfTwo_Is50()
    {
        var report = new ApplicationReport(TestData.Today, TestData.Today,
            [TestData.Application(ApplicationStatus.Refused), TestData.Application(ApplicationStatus.Issued)], new ControlDateCalculator([]));

        Assert.Equal(50m, report.RefusalRate());
    }

    [Fact]
    public void Report_NoApplications_ThrowsNoData() =>
        Assert.Throws<DomainException>(() => new ReportService(new InMemoryApplicationRepository(), new ControlDateCalculator([])).Build(TestData.Today, TestData.Today));

    [Fact]
    public void Retention_Apply_UsesOneAndTwoYears()
    {
        var repository = new InMemoryApplicationRepository();

        new RetentionService(repository, new FixedClock(), new MemoryLog()).Apply();

        Assert.Equal(TestData.Today.AddYears(-2), repository.PurgeArguments!.Value.JournalCutoff);
    }
}
