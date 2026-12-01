namespace VisaUchet.WinForms.Tests;

public sealed class LoginFormTests : IDisposable
{
    private readonly UiTestKit _kit = new();

    public void Dispose() => _kit.Dispose();

    private LoginForm Form(string login, string password)
    {
        var form = new LoginForm(_kit.Services);
        UiTestKit.Field<TextBox>(form, "_login").Text = login;
        UiTestKit.Field<TextBox>(form, "_password").Text = password;
        return form;
    }

    [Fact]
    public void Constructor_HasLoginButtonOnly()
    {
        using var form = new LoginForm(_kit.Services);

        Assert.True(UiTestKit.HasButton(form, "Войти"));
        Assert.Null(form.Employee);
        Assert.True(UiTestKit.Field<TextBox>(form, "_password").UseSystemPasswordChar);
    }

    [Fact]
    public void Login_CorrectPassword_ReturnsEmployee()
    {
        using var form = Form("consul", "Consul#2026");

        UiTestKit.Click(UiTestKit.Button(form, "Войти"));

        Assert.Equal("consul", form.Employee?.Login);
        Assert.Equal(DialogResult.OK, form.DialogResult);
    }

    [Fact]
    public void Login_WrongPassword_ShowsErrorAndClearsPassword()
    {
        using var form = Form("consul", "wrong");

        UiTestKit.Click(UiTestKit.Button(form, "Войти"));

        Assert.Null(form.Employee);
        Assert.Equal(AuthService.InvalidCredentials, Assert.Single(_kit.Messages.Errors));
        Assert.Equal(string.Empty, UiTestKit.Field<TextBox>(form, "_password").Text);
    }
}

public sealed class MainFormTests : IDisposable
{
    private readonly UiTestKit _kit = new();

    public void Dispose() => _kit.Dispose();

    [Theory]
    [InlineData(Role.Operator, "Новая заявка (Ф1)", true)]
    [InlineData(Role.Operator, "Пользователи", false)]
    [InlineData(Role.ConsulOfficer, "Журнал выданных виз (Ф4)", true)]
    [InlineData(Role.ConsulOfficer, "Отчёт о заявках (Ф5)", false)]
    [InlineData(Role.Head, "Отчёт о заявках (Ф5)", true)]
    [InlineData(Role.Admin, "Пользователи", true)]
    [InlineData(Role.Admin, "Новая заявка (Ф1)", false)]
    public void Constructor_ShowsCommandsOfRole(Role role, string command, bool expected)
    {
        using var form = new MainForm(_kit.Services, UiTestKit.Employee(role));

        Assert.Equal(expected, UiTestKit.HasButton(form, command));
        Assert.True(UiTestKit.HasButton(form, "Выход из аккаунта"));
    }

    [Fact]
    public void Constructor_TitleContainsEmployeeAndRole()
    {
        using var form = new MainForm(_kit.Services, UiTestKit.Employee(Role.Head));

        Assert.Contains("Руководитель", form.Text);
        Assert.False(form.LoggedOut);
    }

    [Fact]
    public void ShowAllApplications_FillsList()
    {
        _kit.Register();
        _kit.Register();
        using var form = new MainForm(_kit.Services, UiTestKit.Employee(Role.Operator));

        UiTestKit.Call(form, "ShowAllApplications");

        Assert.Equal(2, UiTestKit.Field<DataGridView>(form, "_results").Rows.Count);
    }

    [Fact]
    public void Search_NothingFound_ShowsMessage()
    {
        _kit.Register();
        using var form = new MainForm(_kit.Services, UiTestKit.Employee(Role.Operator));
        UiTestKit.Field<TextBox>(form, "_query").Text = "ZZZ";

        UiTestKit.Click(UiTestKit.Button(form, "Найти"));

        Assert.Empty(UiTestKit.Field<DataGridView>(form, "_results").Rows.Cast<DataGridViewRow>());
        Assert.Equal("Заявки не найдены.", Assert.Single(_kit.Messages.Infos));
    }

    [Fact]
    public void Constructor_AdminCanSearchApplications()
    {
        using var form = new MainForm(_kit.Services, UiTestKit.Employee(Role.Admin));

        Assert.True(UiTestKit.HasButton(form, "Найти"));
    }
}

public sealed class RegistrationFormTests : IDisposable
{
    private readonly UiTestKit _kit = new();

    public void Dispose() => _kit.Dispose();

    private RegistrationForm Form(string lastName, string firstName, string passport)
    {
        var form = new RegistrationForm(_kit.Services, UiTestKit.Employee(Role.Operator));
        UiTestKit.Field<TextBox>(form, "_lastName").Text = lastName;
        UiTestKit.Field<TextBox>(form, "_firstName").Text = firstName;
        UiTestKit.Field<TextBox>(form, "_passport").Text = passport;
        return form;
    }

    [Fact]
    public void Constructor_FillsDefaults()
    {
        using var form = new RegistrationForm(_kit.Services, UiTestKit.Employee(Role.Operator));

        Assert.Equal("BLR", Choices.Selected<string>(UiTestKit.Field<ComboBox>(form, "_citizenship")));
        Assert.Equal(VisaType.C, Choices.Selected<VisaType>(UiTestKit.Field<ComboBox>(form, "_visaType")));
        Assert.Null(form.RegisteredNumber);
    }

    [Fact]
    public void Register_CorrectData_CreatesApplication()
    {
        using var form = Form("SMITH", "JOHN", "AB1234567");

        UiTestKit.Click(UiTestKit.Button(form, "Зарегистрировать"));

        Assert.Equal("VZ-2026-000001", form.RegisteredNumber);
        Assert.Equal(DialogResult.OK, form.DialogResult);
        Assert.Contains("VZ-2026-000001", Assert.Single(_kit.Messages.Infos));
    }

    [Fact]
    public void Register_EmptyNames_ShowsFieldErrorsAndSavesNothing()
    {
        using var form = Form(string.Empty, string.Empty, "AB1234567");

        UiTestKit.Click(UiTestKit.Button(form, "Зарегистрировать"));

        var errors = UiTestKit.Field<FieldErrors>(form, "_errors");
        Assert.NotEqual(string.Empty, errors.ErrorOf(UiTestKit.Field<TextBox>(form, "_lastName")));
        Assert.Empty(_kit.Applications.Applications);
        Assert.Null(form.RegisteredNumber);
    }

    [Fact]
    public void Register_ShortPassport_IsRejected()
    {
        using var form = Form("SMITH", "JOHN", "AB1234567");
        UiTestKit.Field<DateTimePicker>(form, "_passportExpiry").Value = FixedClock.Monday.AddDays(30);

        UiTestKit.Click(UiTestKit.Button(form, "Зарегистрировать"));

        Assert.Equal(DialogResult.Abort, form.DialogResult);
        Assert.Contains("REG-06", Assert.Single(_kit.Messages.Errors));
        Assert.Empty(_kit.Applications.Applications);
    }

    [Fact]
    public void Register_ExistingApplicantDeclined_SavesNothing()
    {
        _kit.Services.Applications.Register(TestData.Input() with { Citizenship = "BLR" }, TestData.Operator, null);
        using var form = Form("SMITH", "JOHN", "AB1234567");
        UiTestKit.Field<DateTimePicker>(form, "_birthDate").Value = new DateTime(1990, 5, 1);
        _kit.Messages.ConfirmAnswer = false;

        UiTestKit.Click(UiTestKit.Button(form, "Зарегистрировать"));

        Assert.Equal(1, _kit.Messages.Confirms);
        Assert.Single(_kit.Applications.Applications);
    }

    [Fact]
    public void Exit_ClosesWithoutRegistration()
    {
        using var form = Form("SMITH", "JOHN", "AB1234567");

        UiTestKit.Click(UiTestKit.Button(form, "Выйти без регистрации (Esc)"));

        Assert.Equal(DialogResult.Cancel, form.DialogResult);
        Assert.Empty(_kit.Applications.Applications);
    }
}

public sealed class StatusChangeFormTests : IDisposable
{
    private readonly UiTestKit _kit = new();

    public void Dispose() => _kit.Dispose();

    private StatusChangeForm Open(string number)
    {
        var form = new StatusChangeForm(_kit.Services, UiTestKit.Employee(Role.ConsulOfficer), number);
        UiTestKit.Call(form, "LoadCard");
        return form;
    }

    [Fact]
    public void LoadCard_OffersAllowedStatuses()
    {
        using var form = Open(_kit.Register());

        Assert.Equal(3, UiTestKit.Field<ComboBox>(form, "_status").Items.Count);
        Assert.False(UiTestKit.Field<GroupBox>(form, "_visaGroup").Enabled);
    }

    [Fact]
    public void LoadCard_UnknownApplication_ClosesWithError()
    {
        using var form = Open("VZ-2026-999999");

        Assert.Equal(DialogResult.Cancel, form.DialogResult);
        Assert.Single(_kit.Messages.Errors);
    }

    [Fact]
    public void Save_AllowedStatus_ChangesStatus()
    {
        var number = _kit.Register();
        using var form = Open(number);

        UiTestKit.Click(UiTestKit.Button(form, "Сохранить"));

        Assert.Equal(DialogResult.OK, form.DialogResult);
        Assert.Equal(ApplicationStatus.InReview, _kit.Applications.Applications[0].Status);
    }

    [Fact]
    public void Save_ReturnWithoutComment_ShowsFieldError()
    {
        var number = _kit.Register();
        using var form = Open(number);
        Choices.Select(UiTestKit.Field<ComboBox>(form, "_status"), ApplicationStatus.Returned);

        UiTestKit.Click(UiTestKit.Button(form, "Сохранить"));

        Assert.NotEqual(DialogResult.OK, form.DialogResult);
        Assert.NotEqual(string.Empty, UiTestKit.Field<FieldErrors>(form, "_errors").ErrorOf(UiTestKit.Field<TextBox>(form, "_comment")));
        Assert.Equal(ApplicationStatus.Registered, _kit.Applications.Applications[0].Status);
    }

    [Fact]
    public void IssuedSelected_EnablesVisaDataAndIssuesVisa()
    {
        var number = _kit.Register(ApplicationStatus.InReview);
        using var form = Open(number);
        Choices.Select(UiTestKit.Field<ComboBox>(form, "_status"), ApplicationStatus.Issued);
        UiTestKit.Field<TextBox>(form, "_visaNumber").Text = "BLR0000777";
        UiTestKit.Field<NumericUpDown>(form, "_fee").Value = 60m;

        Assert.True(UiTestKit.Field<GroupBox>(form, "_visaGroup").Enabled);
        UiTestKit.Click(UiTestKit.Button(form, "Сохранить"));

        Assert.Equal("BLR0000777", Assert.Single(_kit.Applications.Visas).VisaNumber);
    }
}

public sealed class OutputFormsTests : IDisposable
{
    private readonly UiTestKit _kit = new();

    public void Dispose() => _kit.Dispose();

    [Fact]
    public void ApplicationCardForm_Render_FillsSectionsAndHistory()
    {
        var number = _kit.Register(ApplicationStatus.InReview);
        using var form = new ApplicationCardForm(_kit.Services, UiTestKit.Employee(Role.ConsulOfficer), number);

        form.Render();

        Assert.Equal(2, UiTestKit.Field<DataGridView>(form, "_history").Rows.Count);
        Assert.NotEmpty(UiTestKit.Field<ListView>(form, "_info").Items.Cast<ListViewItem>());
    }

    [Theory]
    [InlineData(Role.ConsulOfficer, true)]
    [InlineData(Role.Operator, false)]
    [InlineData(Role.Admin, false)]
    public void ApplicationCardForm_StatusButtonOnlyForConsul(Role role, bool visible)
    {
        using var form = new ApplicationCardForm(_kit.Services, UiTestKit.Employee(role), _kit.Register());

        form.Render();

        Assert.Equal(visible, form.CanChangeStatus);
    }

    [Fact]
    public void JournalForm_Render_ShowsVisasAndTotals()
    {
        _kit.Register(ApplicationStatus.Issued);
        using var form = new JournalForm(_kit.Services);

        form.Render();

        Assert.Single(UiTestKit.Field<DataGridView>(form, "_grid").Rows.Cast<DataGridViewRow>());
        Assert.Contains("Выдано виз: 1", UiTestKit.Field<Label>(form, "_totals").Text);
    }

    [Fact]
    public void JournalForm_WrongPeriod_ShowsError()
    {
        using var form = new JournalForm(_kit.Services);
        UiTestKit.Field<DateTimePicker>(form, "_to").Value = FixedClock.Monday.AddYears(-1);

        form.Render();

        Assert.Single(_kit.Messages.Errors);
    }

    [Fact]
    public void ReportForm_Render_ShowsIndicators()
    {
        _kit.Register();
        using var form = new ReportForm(_kit.Services);

        form.Render();

        Assert.NotEmpty(UiTestKit.Field<ListView>(form, "_indicators").Items.Cast<ListViewItem>());
    }

    [Fact]
    public void ReportForm_NoData_ShowsMessageAndClears()
    {
        using var form = new ReportForm(_kit.Services);

        form.Render();

        Assert.Equal("Нет данных за выбранный период.", Assert.Single(_kit.Messages.Errors));
        Assert.Empty(UiTestKit.Field<ListView>(form, "_indicators").Items.Cast<ListViewItem>());
    }
}

public sealed class UsersFormTests : IDisposable
{
    private readonly UiTestKit _kit = new();

    public void Dispose() => _kit.Dispose();

    [Fact]
    public void Reload_ShowsEmployees()
    {
        using var form = new UsersForm(_kit.Services);

        UiTestKit.Call(form, "Reload");

        Assert.Single(UiTestKit.Field<DataGridView>(form, "_grid").Rows.Cast<DataGridViewRow>());
    }

    [Fact]
    public void Create_ValidData_AddsEmployee()
    {
        using var form = new UsersForm(_kit.Services);
        UiTestKit.Field<TextBox>(form, "_login").Text = "ivanov";
        UiTestKit.Field<TextBox>(form, "_fullName").Text = "Иванов И. И.";
        UiTestKit.Field<TextBox>(form, "_password").Text = "Pass#2026";

        UiTestKit.Click(UiTestKit.Button(form, "Создать"));

        Assert.Equal(2, _kit.Employees.Employees.Count);
        Assert.Equal(string.Empty, UiTestKit.Field<TextBox>(form, "_password").Text);
    }

    [Fact]
    public void Create_ShortPassword_ShowsError()
    {
        using var form = new UsersForm(_kit.Services);
        UiTestKit.Field<TextBox>(form, "_login").Text = "ivanov";
        UiTestKit.Field<TextBox>(form, "_fullName").Text = "Иванов И. И.";
        UiTestKit.Field<TextBox>(form, "_password").Text = "123";

        UiTestKit.Click(UiTestKit.Button(form, "Создать"));

        Assert.Single(_kit.Employees.Employees);
        Assert.Single(_kit.Messages.Errors);
    }

    [Fact]
    public void Block_NoSelection_ShowsError()
    {
        using var form = new UsersForm(_kit.Services);

        UiTestKit.Click(UiTestKit.Button(form, "Заблокировать"));

        Assert.Equal("Выберите сотрудника в списке.", Assert.Single(_kit.Messages.Errors));
    }
}
