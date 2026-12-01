using VisaUchet.Application;

namespace VisaUchet.Tests;

// Fixed time: Monday 16.11.2026 10:00
internal sealed class FixedClock : IClock
{
    public static readonly DateTime Monday = new(2026, 11, 16, 10, 0, 0);

    public DateTime Now { get; set; } = Monday;
}

// Collects log messages to check what is written to the log
internal sealed class MemoryLog : IAppLog
{
    public List<string> Messages { get; } = [];

    public void Info(string message) => Messages.Add(message);

    public void Error(string message, Exception exception) => Messages.Add($"{message}: {exception.Message}");
}

// Ready-made correct data; each test changes only what it checks
internal static class TestData
{
    public const string Operator = "operator";
    public const string Consul = "consul";
    public const string LongComment = "Комментарий по заявке";

    public static readonly DateOnly Today = DateOnly.FromDateTime(FixedClock.Monday);

    public static ApplicationInput Input(VisaType type = VisaType.C, int periodDays = 14, bool urgent = false) => new(
        "SMITH", "JOHN", new DateOnly(1990, 5, 1), Sex.M, "GBR", "123456789", Today.AddYears(5),
        type, DomainConstants.Categories[10], type == VisaType.D ? Multiplicity.Multiple : Multiplicity.Single,
        Today.AddDays(7), Today.AddDays(7 + periodDays - 1), Math.Min(periodDays, 14), urgent);

    public static VisaIssueInput Visa(VisaParameters requested, string number = "BLR1234567") => new(
        number, requested.ValidFrom, requested.ValidTo, requested.Multiplicity, requested.StayDays, 80m, "EUR");

    public static Applicant Applicant(int id = 0) => new()
    {
        Id = id, LastName = "SMITH", FirstName = "JOHN", BirthDate = new DateOnly(1990, 5, 1), Sex = Sex.M,
        Citizenship = "GBR", PassportNumber = "123456789", PassportExpiry = Today.AddYears(5),
    };

    public static VisaApplication Application(
        ApplicationStatus status = ApplicationStatus.Registered, string number = "VZ-2026-000001", string? category = null)
    {
        var requested = Input().ToParameters();
        var application = new VisaApplication
        {
            Number = number,
            RegistrationDate = FixedClock.Monday,
            Applicant = Applicant(),
            Requested = category is null ? requested : requested with { Category = category },
            ControlDate = Today.AddDays(7),
        };
        application.Register(Operator);
        var at = FixedClock.Monday;
        foreach (var step in PathTo(status))
        {
            at = at.AddDays(1);
            application.ChangeStatus(step, Consul, LongComment, at);
        }

        return application;
    }

    public static IssuedVisa IssuedVisa(string number = "BLR0000001", decimal fee = 60m, string currency = "EUR",
        VisaType type = VisaType.C, DateOnly? issued = null) => new()
    {
        VisaNumber = number, ApplicationNumber = "VZ-2026-000001", IssueDate = issued ?? Today,
        HolderName = "SMITH JOHN", HolderCitizenship = "GBR",
        Parameters = Input(type, type == VisaType.D ? 180 : 14).ToParameters(), Fee = fee, Currency = currency,
        IssuedBy = Consul,
    };

    public static Employee Employee(Role role = Role.ConsulOfficer, string password = "Consul#2026") => new()
    {
        Login = "consul", FullName = "Петров П. П.", Role = role, PasswordHash = PasswordHasher.Hash(password),
    };

    private static ApplicationStatus[] PathTo(ApplicationStatus status) => status switch
    {
        ApplicationStatus.Registered => [],
        ApplicationStatus.Returned => [ApplicationStatus.Returned],
        ApplicationStatus.Withdrawn => [ApplicationStatus.Withdrawn],
        ApplicationStatus.Issued => [ApplicationStatus.InReview, ApplicationStatus.Issued],
        ApplicationStatus.Refused => [ApplicationStatus.InReview, ApplicationStatus.Refused],
        ApplicationStatus.Cancelled => [ApplicationStatus.InReview, ApplicationStatus.Issued, ApplicationStatus.Cancelled],
        ApplicationStatus.Interview => [ApplicationStatus.InReview, ApplicationStatus.Interview],
        ApplicationStatus.OnApproval => [ApplicationStatus.InReview, ApplicationStatus.OnApproval],
        _ => [ApplicationStatus.InReview],
    };
}
