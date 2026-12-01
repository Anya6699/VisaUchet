namespace VisaUchet.WinForms.Tests;

public sealed class OutputFormTests : IDisposable
{
    private readonly UiTestKit _kit = new();

    public void Dispose() => _kit.Dispose();

    // Exposes the protected members of the base class to the tests
    private sealed class TestOutputForm(Services services) : OutputForm(services, "Тестовый документ")
    {
        public int Renders { get; private set; }

        public IReadOnlyList<string> Lines { get; set; } = ["Строка"];

        public override void Render() => Renders++;

        public IReadOnlyList<string> PrintLines() => GetPrintLines();

        public void Rendered() => MarkRendered();

        public Button Pdf() => PdfButton();

        public string Title => ReportTitle;

        public DateTime CreatedTime => CreatedAt;

        public Services Source => Services;

        protected override IReadOnlyList<string> GetPrintLines() => Lines;
    }

    [Fact]
    public void Constructor_SetsTitleAndCreationTime()
    {
        using var form = new TestOutputForm(_kit.Services);

        Assert.Equal("Тестовый документ", form.Title);
        Assert.Equal($"{Ui.Title} – Тестовый документ", form.Text);
        Assert.Equal(FixedClock.Monday, form.CreatedTime);
        Assert.Same(_kit.Services, form.Source);
    }

    [Fact]
    public void MarkRendered_UpdatesCreationTime()
    {
        using var form = new TestOutputForm(_kit.Services);
        _kit.Clock.Now = FixedClock.Monday.AddHours(3);

        form.Rendered();

        Assert.Equal(FixedClock.Monday.AddHours(3), form.CreatedTime);
    }

    [Fact]
    public void PdfButton_HasCaption()
    {
        using var form = new TestOutputForm(_kit.Services);

        Assert.Equal("Сохранить в PDF", form.Pdf().Text);
    }

    [Fact]
    public void PdfButton_NoData_ShowsMessageWithoutDialog()
    {
        using var form = new TestOutputForm(_kit.Services) { Lines = [] };

        UiTestKit.Click(form.Pdf());

        Assert.Contains("Нет данных", Assert.Single(_kit.Messages.Infos));
    }

    [Fact]
    public void GetPrintLines_ReturnsContentOfDerivedForm()
    {
        using var form = new TestOutputForm(_kit.Services);

        Assert.Equal(new[] { "Строка" }, form.PrintLines());
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    public void ExportPdf_EmptyPath_Throws(string path)
    {
        using var form = new TestOutputForm(_kit.Services);

        Assert.ThrowsAny<ArgumentException>(() => form.ExportPdf(path));
    }

    [Fact]
    public void Form_IsExportable()
    {
        using var form = new TestOutputForm(_kit.Services);

        Assert.IsAssignableFrom<IExportable>(form);
    }
}

public sealed class CardSectionsTests : IDisposable
{
    private readonly UiTestKit _kit = new();

    public void Dispose() => _kit.Dispose();

    [Fact]
    public void Build_WithoutVisa_ReturnsThreeSections()
    {
        var card = _kit.Services.Applications.GetCard(_kit.Register());

        var sections = CardSections.Build(card);

        Assert.Equal(new[] { "Заявка", "Заявитель", "Запрошенная виза" }, sections.Select(s => s.Section));
        Assert.Contains(sections[1].Items, i => i is ("Гражданство", "GBR – Великобритания"));
    }

    [Fact]
    public void Build_WithVisa_AddsIssuedVisaSection()
    {
        var card = _kit.Services.Applications.GetCard(_kit.Register(ApplicationStatus.Issued));

        var sections = CardSections.Build(card);

        Assert.Equal("Выданная виза", sections[^1].Section);
        Assert.Contains(sections[^1].Items, i => i is ("Консульский сбор", "EUR 80.00") or ("Консульский сбор", "EUR 80,00"));
    }

    [Fact]
    public void Build_OverdueApplication_MarksControlDate()
    {
        var number = _kit.Register(ApplicationStatus.InReview);
        _kit.Clock.Now = FixedClock.Monday.AddDays(30);

        var sections = CardSections.Build(_kit.Services.Applications.GetCard(number));

        Assert.Contains(sections[0].Items, i => i.Caption == "Контрольный срок" && i.Value.EndsWith("(просрочена)"));
    }
}

public sealed class ServicesTests : IDisposable
{
    private readonly UiTestKit _kit = new();

    public void Dispose() => _kit.Dispose();

    [Fact]
    public void Compose_CreatesAllServices()
    {
        var services = _kit.Services;

        Assert.NotNull(services.Applications);
        Assert.NotNull(services.Journal);
        Assert.NotNull(services.Reports);
        Assert.NotNull(services.Auth);
        Assert.NotNull(services.Users);
        Assert.NotNull(services.Retention);
        Assert.Same(_kit.Clock, services.Clock);
        Assert.Equal("test", services.Settings.ConnectionString);
    }

    [Fact]
    public void Compose_NullRepository_Throws() => Assert.Throws<ArgumentNullException>(() =>
        Services.Compose(new AppSettings { ConnectionString = "x" }, _kit.Log, _kit.Clock, null!, _kit.Employees, []));

    [Fact]
    public void Compose_NullSettings_Throws() => Assert.Throws<ArgumentNullException>(() =>
        Services.Compose(null!, _kit.Log, _kit.Clock, _kit.Applications, _kit.Employees, []));

    [Fact]
    public void Create_NullSettings_Throws() => Assert.Throws<ArgumentNullException>(() => Services.Create(null!, _kit.Log));
}
