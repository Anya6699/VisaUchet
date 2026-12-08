namespace VisaUchet.WinForms.Tests;

public class TextTableTests
{
    [Fact]
    public void Format_AlignsColumnsByLongestValue()
    {
        var lines = TextTable.Format(["№", "Номер"], [["1", "BLR0000101"]]).ToList();

        Assert.Equal("№  Номер", lines[0]);
        Assert.Equal("1  BLR0000101", lines[2]);
    }

    [Fact]
    public void Format_RowWithOtherCellCount_Throws() =>
        Assert.Throws<ArgumentException>(() => TextTable.Format(["A", "B"], [["1"]]).ToList());
}

public sealed class OutputFormTests : IDisposable
{
    private readonly UiTestKit _kit = new();

    public void Dispose() => _kit.Dispose();

    // Exposes the protected members of the base class to the tests
    private sealed class TestOutputForm(Services services) : OutputForm(services, "Тестовый документ")
    {
        public string Title => ReportTitle;

        public override void Render() => MarkRendered();

        public IReadOnlyList<string> PrintLines() => GetPrintLines();

        protected override IReadOnlyList<string> GetPrintLines() => ["Строка"];
    }

    [Fact]
    public void Constructor_SetsTitle()
    {
        using var form = new TestOutputForm(_kit.Services);

        Assert.Equal("Тестовый документ", form.Title);
        Assert.Equal($"{Ui.Title} – Тестовый документ", form.Text);
    }

    [Fact]
    public void GetPrintLines_ReturnsContentOfDerivedForm()
    {
        using var form = new TestOutputForm(_kit.Services);

        Assert.Equal(new[] { "Строка" }, form.PrintLines());
    }
}

public sealed class LoginFormTests : IDisposable
{
    private readonly UiTestKit _kit = new();

    public void Dispose() => _kit.Dispose();

    private LoginForm Login(string password)
    {
        var form = new LoginForm(_kit.Services);
        UiTestKit.Field<TextBox>(form, "_login").Text = "consul";
        UiTestKit.Field<TextBox>(form, "_password").Text = password;
        UiTestKit.Click(UiTestKit.Button(form, "Войти"));
        return form;
    }

    [Fact]
    public void Login_CorrectPassword_ReturnsEmployee()
    {
        using var form = Login("Consul#2026");

        Assert.Equal("consul", form.Employee?.Login);
    }

    [Fact]
    public void Login_WrongPassword_ShowsError()
    {
        using var form = Login("wrong");

        Assert.Null(form.Employee);
        Assert.Equal(AuthService.InvalidCredentials, Assert.Single(_kit.Messages.Errors));
    }
}

public class ChoicesTests
{
    [Fact]
    public void Selected_NothingSelected_Throws()
    {
        using var combo = Choices.Combo(Array.Empty<Choice<string>>());

        Assert.Throws<DomainException>(() => Choices.Selected<string>(combo));
    }
}
