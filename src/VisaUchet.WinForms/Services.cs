using Microsoft.Data.SqlClient;
using VisaUchet.Infrastructure;

namespace VisaUchet.WinForms;

// Composition root: the only place that knows concrete implementations
public sealed class Services
{
    private Services(AppSettings settings, IAppLog log, IClock clock)
    {
        Settings = settings;
        Log = log;
        Clock = clock;
    }

    public AppSettings Settings { get; }

    public IAppLog Log { get; }

    public IClock Clock { get; }

    public ApplicationService Applications { get; private init; } = null!;

    public VisaJournalService Journal { get; private init; } = null!;

    public ReportService Reports { get; private init; } = null!;

    public AuthService Auth { get; private init; } = null!;

    public UserAdminService Users { get; private init; } = null!;

    public RetentionService Retention { get; private init; } = null!;

    public static Services Create(AppSettings settings, IAppLog log)
    {
        ArgumentNullException.ThrowIfNull(settings);
        var connections = new DbConnectionFactory(SqlClientFactory.Instance, settings.ConnectionString);
        return Compose(
            settings,
            log,
            new SystemClock(),
            new SqlApplicationRepository(connections),
            new SqlEmployeeRepository(connections),
            new SqlHolidayRepository(connections).All());
    }

    // Builds the services from storage implementations; used by Create and by the tests
    internal static Services Compose(
        AppSettings settings,
        IAppLog log,
        IClock clock,
        IApplicationRepository applications,
        IEmployeeRepository employees,
        IEnumerable<DateOnly> holidays)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(log);
        ArgumentNullException.ThrowIfNull(clock);
        var calculator = new ControlDateCalculator(holidays);
        return new Services(settings, log, clock)
        {
            Applications = new ApplicationService(applications, StatusRules.Default, calculator, clock, log),
            Journal = new VisaJournalService(applications),
            Reports = new ReportService(applications, calculator),
            Auth = new AuthService(employees, clock, log),
            Users = new UserAdminService(employees, log),
            Retention = new RetentionService(applications, clock, log),
        };
    }
}
