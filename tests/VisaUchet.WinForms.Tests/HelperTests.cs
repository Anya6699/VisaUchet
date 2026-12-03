namespace VisaUchet.WinForms.Tests;

public class TextTableTests
{
    [Fact]
    public void Format_AlignsColumnsByLongestValue()
    {
        var lines = TextTable.Format(["№", "Номер"], [["1", "BLR0000101"], ["12", "B"]]).ToList();

        Assert.Equal("№   Номер", lines[0]);
        Assert.Equal("--  ----------", lines[1]);
        Assert.Equal("1   BLR0000101", lines[2]);
        Assert.Equal("12  B", lines[3]);
    }

    [Fact]
    public void Format_NoRows_ReturnsHeaderAndRule() => Assert.Equal(2, TextTable.Format(["A", "B"], []).Count());

    [Fact]
    public void Format_RowWithOtherCellCount_Throws() =>
        Assert.Throws<ArgumentException>(() => TextTable.Format(["A", "B"], [["1"]]).ToList());

    [Fact]
    public void Pairs_AlignsCaptionsAndEndsWithEmptyLine()
    {
        var lines = TextTable.Pairs("Заявка", [("Номер", "VZ-2026-000001"), ("Статус", "Отказано")]).ToList();

        Assert.Equal("ЗАЯВКА", lines[0]);
        Assert.Equal("  Номер   VZ-2026-000001", lines[1]);
        Assert.Equal("  Статус  Отказано", lines[2]);
        Assert.Equal(string.Empty, lines[^1]);
    }

    [Fact]
    public void Pairs_NoItems_ReturnsTitleOnly() => Assert.Equal(new[] { "ПУСТО", string.Empty }, TextTable.Pairs("Пусто", []));
}

public class ChoiceTests
{
    [Fact]
    public void Constructor_KeepsValueAndShowsText()
    {
        var choice = new Choice<VisaType>(VisaType.D, "D – долгосрочная");

        Assert.Equal(VisaType.D, choice.Value);
        Assert.Equal("D – долгосрочная", choice.ToString());
    }

    [Fact]
    public void Combo_SelectsFirstItem()
    {
        using var combo = Choices.Combo(Choices.VisaTypes(), 100);

        Assert.Equal(VisaType.B, Choices.Selected<VisaType>(combo));
        Assert.Equal(100, combo.Width);
        Assert.Equal(ComboBoxStyle.DropDownList, combo.DropDownStyle);
    }

    [Fact]
    public void Combo_NoItems_NothingSelected()
    {
        using var combo = Choices.Combo(Array.Empty<Choice<string>>());

        Assert.Equal(-1, combo.SelectedIndex);
    }

    [Fact]
    public void Selected_NothingSelected_Throws()
    {
        using var combo = Choices.Combo(Array.Empty<Choice<string>>());

        Assert.Throws<DomainException>(() => Choices.Selected<string>(combo));
    }

    [Fact]
    public void Select_ExistingValue_SelectsIt()
    {
        using var combo = Choices.Combo(Choices.CountryList());

        Choices.Select(combo, "BLR");

        Assert.Equal("BLR", Choices.Selected<string>(combo));
    }

    [Fact]
    public void Select_MissingValue_KeepsSelection()
    {
        using var combo = Choices.Combo(Choices.Multiplicities());

        Choices.Select(combo, (Multiplicity)42);

        Assert.Equal(Multiplicity.Single, Choices.Selected<Multiplicity>(combo));
    }

    [Fact]
    public void Lists_ContainAllValues()
    {
        Assert.Equal(3, Choices.VisaTypes().Count());
        Assert.Equal(3, Choices.Multiplicities().Count());
        Assert.Equal(2, Choices.Sexes().Count());
        Assert.Equal(Enum.GetValues<Role>().Length, Choices.Roles().Count());
        Assert.Equal(Countries.Codes.Count, Choices.CountryList().Count());
        Assert.Equal(new[] { "EUR", "USD", "BYN" }, Choices.Strings(DomainConstants.Currencies).Select(c => c.Text));
    }
}

public sealed class UiTests : IDisposable
{
    private readonly UiTestKit _kit = new();

    public void Dispose() => _kit.Dispose();

    [Fact]
    public void Grid_HasColumns()
    {
        using var grid = Ui.Grid(3);

        Assert.Equal(3, grid.ColumnCount);
        Assert.Equal(DockStyle.Top, grid.Dock);
    }

    [Fact]
    public void AddRow_AddsCaptionAndControl()
    {
        using var grid = Ui.Grid(2);
        using var box = new TextBox();

        Ui.AddRow(grid, "Логин", box);

        Assert.Equal("Логин", grid.Controls[0].Text);
        Assert.Same(box, grid.Controls[1]);
    }

    [Fact]
    public void Button_ClickCallsHandler()
    {
        var clicks = 0;
        using var button = Ui.Button("ОК", (_, _) => clicks++);

        UiTestKit.Click(button);

        Assert.Equal(1, clicks);
        Assert.Equal("ОК", button.Text);
    }

    [Fact]
    public void DatePickerAndDate_RoundTrip()
    {
        using var picker = Ui.DatePicker(new DateOnly(2026, 12, 31));

        Assert.Equal(new DateOnly(2026, 12, 31), Ui.Date(picker));
        Assert.Equal(Ui.DateFormat, picker.CustomFormat);
    }

    [Fact]
    public void Table_IsReadOnly()
    {
        using var table = Ui.Table();

        Assert.True(table.ReadOnly);
        Assert.False(table.AllowUserToAddRows);
    }

    [Fact]
    public void Columns_ReplacesHeaders()
    {
        using var table = Ui.Table();
        Ui.Columns(table, "A", "B");

        Ui.Columns(table, "C");

        Assert.Equal("C", Assert.Single(table.Columns.Cast<DataGridViewColumn>()).HeaderText);
    }

    [Fact]
    public void Buttons_DockedBottomWithControls()
    {
        using var panel = Ui.Buttons(new Button(), new Button());

        Assert.Equal(DockStyle.Bottom, panel.Dock);
        Assert.Equal(2, panel.Controls.Count);
    }

    [Fact]
    public void Run_Success_ReturnsTrue() => Assert.True(Ui.Run(_kit.Log, () => { }));

    [Fact]
    public void Run_DomainErrorWithoutFields_ShowsMessage()
    {
        Assert.False(Ui.Run(_kit.Log, () => throw new DomainException("Нет данных")));

        Assert.Equal("Нет данных", Assert.Single(_kit.Messages.Errors));
    }

    [Fact]
    public void Run_DomainErrorWithFields_ShowsAtField()
    {
        using var form = new Form();
        using var box = new TextBox();
        var errors = new FieldErrors(form).Map("Name", box);

        Assert.False(Ui.Run(_kit.Log, () => throw new DomainException([new FieldError("Name", "Обязательное поле")]), errors));

        Assert.Equal("Обязательное поле", errors.ErrorOf(box));
        Assert.Empty(_kit.Messages.Errors);
    }

    [Fact]
    public void Run_DatabaseError_LogsDetailsAndShowsShortMessage()
    {
        Assert.False(Ui.Run(_kit.Log, () => throw new FakeDbException("timeout on server")));

        Assert.Contains("timeout on server", Assert.Single(_kit.Log.Messages));
        Assert.DoesNotContain("timeout", Assert.Single(_kit.Messages.Errors));
    }

    [Fact]
    public void Run_UnexpectedError_IsNotHidden() =>
        Assert.Throws<InvalidOperationException>(() => Ui.Run(_kit.Log, () => throw new InvalidOperationException()));

    [Fact]
    public void InfoAndConfirm_UseMessageSink()
    {
        _kit.Messages.ConfirmAnswer = false;

        Ui.Info("Готово");

        Assert.False(Ui.Confirm("Продолжить?"));
        Assert.Equal("Готово", Assert.Single(_kit.Messages.Infos));
    }

    private sealed class FakeDbException(string message) : System.Data.Common.DbException(message);
}

public sealed class FieldErrorsTests : IDisposable
{
    private readonly UiTestKit _kit = new();
    private readonly Form _form = new();
    private readonly TextBox _name = new();
    private readonly TextBox _passport = new();
    private readonly FieldErrors _errors;

    public FieldErrorsTests() => _errors = new FieldErrors(_form).Map("Name", _name).Map("Passport", _passport);

    public void Dispose()
    {
        _form.Dispose();
        _kit.Dispose();
    }

    [Fact]
    public void Map_ReturnsSameInstance() => Assert.Same(_errors, _errors.Map("Other", new TextBox()));

    [Fact]
    public void Show_TwoErrorsOfOneField_AreJoined()
    {
        _errors.Show([new FieldError("Name", "Первая"), new FieldError("Name", "Вторая")]);

        Assert.Equal("Первая\nВторая", _errors.ErrorOf(_name));
        Assert.Equal(string.Empty, _errors.ErrorOf(_passport));
    }

    [Fact]
    public void Show_UnmappedField_ShowsMessage()
    {
        _errors.Show([new FieldError("Unknown", "Общая ошибка")]);

        Assert.Equal("Общая ошибка", Assert.Single(_kit.Messages.Errors));
    }

    [Fact]
    public void Show_ReplacesPreviousErrors()
    {
        _errors.Show([new FieldError("Name", "Старая")]);

        _errors.Show([new FieldError("Passport", "Новая")]);

        Assert.Equal(string.Empty, _errors.ErrorOf(_name));
        Assert.Equal("Новая", _errors.ErrorOf(_passport));
    }

    [Fact]
    public void Clear_RemovesAllErrors()
    {
        _errors.Show([new FieldError("Name", "Ошибка")]);

        _errors.Clear();

        Assert.Equal(string.Empty, _errors.ErrorOf(_name));
    }
}

public sealed class IdleTrackerTests
{
    private const int WmKeyDown = 0x0100;
    private const int WmPaint = 0x000F;
    private readonly FixedClock _clock = new();

    [Fact]
    public void Check_LimitReached_RaisesTimedOut()
    {
        using var tracker = new IdleTracker(TimeSpan.FromMinutes(30), _clock);
        var raised = 0;
        tracker.TimedOut += (_, _) => raised++;
        _clock.Now += TimeSpan.FromMinutes(30);

        tracker.Check();

        Assert.Equal(1, raised);
    }

    [Fact]
    public void Check_BeforeLimit_DoesNotRaise()
    {
        using var tracker = new IdleTracker(TimeSpan.FromMinutes(30), _clock);
        var raised = false;
        tracker.TimedOut += (_, _) => raised = true;
        _clock.Now += TimeSpan.FromMinutes(29);

        tracker.Check();

        Assert.False(raised);
    }

    [Fact]
    public void PreFilterMessage_KeyPress_ResetsIdleTime()
    {
        using var tracker = new IdleTracker(TimeSpan.FromMinutes(30), _clock);
        var raised = false;
        tracker.TimedOut += (_, _) => raised = true;
        _clock.Now += TimeSpan.FromMinutes(20);
        var message = Message.Create(IntPtr.Zero, WmKeyDown, IntPtr.Zero, IntPtr.Zero);

        Assert.False(tracker.PreFilterMessage(ref message));
        _clock.Now += TimeSpan.FromMinutes(20);
        tracker.Check();

        Assert.False(raised);
    }

    [Fact]
    public void PreFilterMessage_OtherMessage_DoesNotResetIdleTime()
    {
        using var tracker = new IdleTracker(TimeSpan.FromMinutes(30), _clock);
        var raised = false;
        tracker.TimedOut += (_, _) => raised = true;
        _clock.Now += TimeSpan.FromMinutes(20);
        var message = Message.Create(IntPtr.Zero, WmPaint, IntPtr.Zero, IntPtr.Zero);
        tracker.PreFilterMessage(ref message);
        _clock.Now += TimeSpan.FromMinutes(10);

        tracker.Check();

        Assert.True(raised);
    }
}
