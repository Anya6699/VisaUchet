using VisaUchet.Application;

namespace VisaUchet.Tests.Application;

public class ApplicationReportTests
{
    private static readonly ControlDateCalculator Calculator = new([]);

    private static ApplicationReport Report(params VisaApplication[] applications) =>
        new(TestData.Today, TestData.Today, applications, Calculator);

    [Fact]
    public void Constructor_NullApplications_Throws() =>
        Assert.Throws<ArgumentNullException>(() => new ApplicationReport(TestData.Today, TestData.Today, null!, Calculator));

    [Fact]
    public void Constructor_NullCalculator_Throws() =>
        Assert.Throws<ArgumentNullException>(() => new ApplicationReport(TestData.Today, TestData.Today, [], null!));

    [Fact]
    public void Constructor_KeepsPeriod()
    {
        var report = new ApplicationReport(TestData.Today, TestData.Today.AddDays(5), [], Calculator);

        Assert.Equal(TestData.Today.AddDays(5), report.To);
        Assert.Equal(TestData.Today, report.From);
    }

    [Fact]
    public void RegisteredCount_CountsApplications() =>
        Assert.Equal(2, Report(TestData.Application(), TestData.Application(ApplicationStatus.InReview)).RegisteredCount());

    [Fact]
    public void CountByStatus_GroupsCurrentStatuses()
    {
        var counts = Report(TestData.Application(), TestData.Application(), TestData.Application(ApplicationStatus.Refused)).CountByStatus();

        Assert.Equal(2, counts[ApplicationStatus.Registered]);
        Assert.Equal(1, counts[ApplicationStatus.Refused]);
        Assert.False(counts.ContainsKey(ApplicationStatus.Issued));
    }

    [Fact]
    public void CountByCategory_GroupsCategories()
    {
        var counts = Report(TestData.Application(category: "вучоба"), TestData.Application(), TestData.Application()).CountByCategory();

        Assert.Equal(1, counts["вучоба"]);
        Assert.Equal(2, counts[DomainConstants.Categories[10]]);
    }

    [Fact]
    public void RefusalRate_NoDecisions_ReturnsNull() => Assert.Null(Report(TestData.Application()).RefusalRate());

    [Fact]
    public void RefusalRate_OneOfThree_RoundedToOneDecimal() =>
        Assert.Equal(33.3m, Report(TestData.Application(ApplicationStatus.Refused), TestData.Application(ApplicationStatus.Issued),
            TestData.Application(ApplicationStatus.Issued)).RefusalRate());

    [Fact]
    public void RefusalRate_CancelledVisaCountsAsIssued() =>
        Assert.Equal(50m, Report(TestData.Application(ApplicationStatus.Refused), TestData.Application(ApplicationStatus.Cancelled)).RefusalRate());

    [Fact]
    public void AverageReviewDays_NoDecisions_ReturnsNull() => Assert.Null(Report(TestData.Application()).AverageReviewDays());

    [Fact]
    public void AverageReviewDays_CountsWorkingDaysToDecision() =>
        Assert.Equal(2m, Report(TestData.Application(ApplicationStatus.Issued)).AverageReviewDays());

    [Fact]
    public void OverdueDecisions_DecisionBeforeControlDate_IsZero() =>
        Assert.Equal(0, Report(TestData.Application(ApplicationStatus.Issued)).OverdueDecisions());

    [Fact]
    public void OverdueDecisions_DecisionAfterControlDate_IsCounted()
    {
        var late = new VisaApplication
        {
            Number = "VZ-2026-000005", RegistrationDate = FixedClock.Monday, Applicant = TestData.Applicant(),
            Requested = TestData.Input().ToParameters(), ControlDate = TestData.Today.AddDays(1),
        };
        late.Register(TestData.Operator);
        late.ChangeStatus(ApplicationStatus.InReview, TestData.Consul, null, FixedClock.Monday);
        late.ChangeStatus(ApplicationStatus.Refused, TestData.Consul, null, FixedClock.Monday.AddDays(3));

        Assert.Equal(1, Report(late).OverdueDecisions());
    }
}

public class ReportServiceTests
{
    private readonly InMemoryApplicationRepository _repository = new();
    private readonly ControlDateCalculator _calculator = new([]);

    [Fact]
    public void Constructor_NullRepository_Throws() => Assert.Throws<ArgumentNullException>(() => new ReportService(null!, _calculator));

    [Fact]
    public void Constructor_NullCalculator_Throws() => Assert.Throws<ArgumentNullException>(() => new ReportService(_repository, null!));

    [Fact]
    public void Build_ApplicationsInPeriod_ReturnsReport()
    {
        _repository.Add(TestData.Application());

        Assert.Equal(1, new ReportService(_repository, _calculator).Build(TestData.Today, TestData.Today).RegisteredCount());
    }

    [Fact]
    public void Build_NoApplications_ThrowsNoData()
    {
        var error = Assert.Throws<DomainException>(() => new ReportService(_repository, _calculator).Build(TestData.Today, TestData.Today));

        Assert.Equal("Нет данных за выбранный период.", error.Message);
    }

    [Fact]
    public void Build_EndBeforeStart_Throws() =>
        Assert.Throws<DomainException>(() => new ReportService(_repository, _calculator).Build(TestData.Today, TestData.Today.AddDays(-1)));
}
