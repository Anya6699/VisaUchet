using VisaUchet.Application;

namespace VisaUchet.Tests.Application;

public class VisaJournalTests
{
    private static readonly JournalFilter Month = VisaJournalService.DefaultFilter(TestData.Today);

    [Fact]
    public void Constructor_NullFilter_Throws() => Assert.Throws<ArgumentNullException>(() => new VisaJournal(null!, []));

    [Fact]
    public void Constructor_NullRecords_Throws() => Assert.Throws<ArgumentNullException>(() => new VisaJournal(Month, null!));

    [Fact]
    public void Constructor_SortsByDateThenNumber()
    {
        var journal = new VisaJournal(Month, [
            TestData.IssuedVisa("BLR0000003", issued: TestData.Today),
            TestData.IssuedVisa("BLR0000002", issued: TestData.Today.AddDays(-1)),
            TestData.IssuedVisa("BLR0000001", issued: TestData.Today),
        ]);

        Assert.Equal(new[] { "BLR0000002", "BLR0000001", "BLR0000003" }, journal.Rows.Select(v => v.VisaNumber));
    }

    [Fact]
    public void Constructor_FilterByType_KeepsOnlyType()
    {
        var journal = new VisaJournal(Month with { Type = VisaType.D }, [TestData.IssuedVisa(), TestData.IssuedVisa("BLR0000002", type: VisaType.D)]);

        Assert.Equal(VisaType.D, Assert.Single(journal.Rows).Parameters.Type);
    }

    [Fact]
    public void Constructor_FilterByState_KeepsOnlyCancelled()
    {
        var cancelled = TestData.IssuedVisa("BLR0000002");
        cancelled.Cancel("Ошибка в данных", TestData.Today);

        var journal = new VisaJournal(Month with { State = VisaState.Cancelled }, [TestData.IssuedVisa(), cancelled]);

        Assert.Same(cancelled, Assert.Single(journal.Rows));
    }

    [Fact]
    public void Totals_CountAndSumByCurrency()
    {
        var cancelled = TestData.IssuedVisa("BLR0000002", 70m);
        cancelled.Cancel("Ошибка в данных", TestData.Today);
        var journal = new VisaJournal(Month, [TestData.IssuedVisa(fee: 60m), cancelled, TestData.IssuedVisa("BLR0000003", 100m, "USD")]);

        Assert.Equal(3, journal.CountVisas());
        Assert.Equal(1, journal.CountCancelled());
        Assert.Equal(130m, journal.TotalFee("EUR"));
        Assert.Equal(100m, journal.TotalFee("USD"));
    }

    [Fact]
    public void TotalFee_CurrencyNotPresent_ReturnsZero() =>
        Assert.Equal(0m, new VisaJournal(Month, [TestData.IssuedVisa()]).TotalFee("BYN"));

    [Fact]
    public void Currencies_InStandardOrder() =>
        Assert.Equal(new[] { "EUR", "USD" }, new VisaJournal(Month, [TestData.IssuedVisa("BLR0000002", 1m, "USD"), TestData.IssuedVisa()]).Currencies());

    [Fact]
    public void EmptyJournal_HasZeroTotals()
    {
        var journal = new VisaJournal(Month, []);

        Assert.Equal(0, journal.CountVisas());
        Assert.Empty(journal.Currencies());
    }
}

public class VisaJournalServiceTests
{
    private readonly InMemoryApplicationRepository _repository = new();

    [Fact]
    public void Constructor_NullRepository_Throws() => Assert.Throws<ArgumentNullException>(() => new VisaJournalService(null!));

    [Fact]
    public void Query_ReturnsVisasOfPeriod()
    {
        _repository.Visas.Add(TestData.IssuedVisa());
        _repository.Visas.Add(TestData.IssuedVisa("BLR0000002", issued: TestData.Today.AddMonths(-2)));

        var journal = new VisaJournalService(_repository).Query(VisaJournalService.DefaultFilter(TestData.Today));

        Assert.Equal("BLR0000001", Assert.Single(journal.Rows).VisaNumber);
    }

    [Fact]
    public void Query_EndBeforeStart_Throws() =>
        Assert.Throws<DomainException>(() => new VisaJournalService(_repository).Query(new JournalFilter(TestData.Today, TestData.Today.AddDays(-1), null, null)));

    [Fact]
    public void Query_NullFilter_Throws() => Assert.Throws<ArgumentNullException>(() => new VisaJournalService(_repository).Query(null!));

    [Theory]
    [InlineData(2026, 11, 16, 30)]
    [InlineData(2028, 2, 10, 29)]
    [InlineData(2026, 12, 31, 31)]
    public void DefaultFilter_IsCurrentMonth(int year, int month, int day, int lastDay)
    {
        var filter = VisaJournalService.DefaultFilter(new DateOnly(year, month, day));

        Assert.Equal(new DateOnly(year, month, 1), filter.From);
        Assert.Equal(new DateOnly(year, month, lastDay), filter.To);
        Assert.Null(filter.Type);
        Assert.Null(filter.State);
    }
}
