using System.Reflection;

namespace VisaUchet.WinForms.Tests;

// Records messages instead of showing modal windows
internal sealed class RecordingMessages : IUserMessages
{
    public List<string> Errors { get; } = [];

    public List<string> Infos { get; } = [];

    public bool ConfirmAnswer { get; set; } = true;

    public int Confirms { get; private set; }

    public void Error(string message) => Errors.Add(message);

    public void Info(string message) => Infos.Add(message);

    public bool Confirm(string message)
    {
        Confirms++;
        return ConfirmAnswer;
    }
}

// Services on in-memory repositories and helpers for working with forms that are not shown
internal sealed class UiTestKit : IDisposable
{
    private readonly IUserMessages _previous = Ui.Messages;

    public UiTestKit()
    {
        Ui.Messages = Messages;
        Employees.Add(TestData.Employee(Role.ConsulOfficer));
        Services = Services.Compose(new AppSettings { ConnectionString = "test" }, Log, Clock, Applications, Employees, []);
    }

    public RecordingMessages Messages { get; } = new();

    public MemoryLog Log { get; } = new();

    public FixedClock Clock { get; } = new();

    public InMemoryApplicationRepository Applications { get; } = new();

    public InMemoryEmployeeRepository Employees { get; } = new();

    public Services Services { get; }

    public void Dispose() => Ui.Messages = _previous;

    public string Register(ApplicationStatus status = ApplicationStatus.Registered)
    {
        var number = Services.Applications.Register(TestData.Input(), TestData.Operator, null).Number;
        if (status != ApplicationStatus.Registered)
        {
            Services.Applications.ChangeStatus(new StatusChangeRequest(number, ApplicationStatus.InReview, null, null), TestData.Consul);
        }

        if (status == ApplicationStatus.Issued)
        {
            Services.Applications.IssueVisa(number, TestData.Visa(Applications.Applications[^1].Requested), TestData.Consul, null);
        }

        return number;
    }

    public static Employee Employee(Role role) =>
        new() { Login = role.ToString().ToLowerInvariant(), FullName = "Тестовый сотрудник", Role = role, PasswordHash = "x" };

    public static T Field<T>(object owner, string name) =>
        (T)(owner.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(owner)
            ?? throw new MissingFieldException(owner.GetType().Name, name));

    public static void Call(object owner, string method) =>
        (owner.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic)
            ?? throw new MissingMethodException(owner.GetType().Name, method)).Invoke(owner, null);

    // Raises Click like a user would; PerformClick does nothing on a form that is not shown
    public static void Click(Button button) =>
        typeof(Button).GetMethod("OnClick", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(button, [EventArgs.Empty]);

    public static IEnumerable<Control> All(Control root) => root.Controls.Cast<Control>().SelectMany(c => All(c).Prepend(c));

    public static Button Button(Control root, string text) => All(root).OfType<Button>().Single(b => b.Text == text);

    public static bool HasButton(Control root, string text) => All(root).OfType<Button>().Any(b => b.Text == text);
}
