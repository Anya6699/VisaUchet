using VisaUchet.Domain;

namespace VisaUchet.Infrastructure;

// Mapping of enumerations to storage codes used in the database CHECK constraints
internal static class Codes
{
    private const string ValidState = "VALID";
    private const string CancelledState = "CANCELLED";

    private static readonly IReadOnlyDictionary<Role, string> RoleCodes = new Dictionary<Role, string>
    {
        [Role.Operator] = "OPERATOR",
        [Role.ConsulOfficer] = "CONSUL_OFFICER",
        [Role.Head] = "HEAD",
        [Role.Admin] = "ADMIN",
    };

    public static string Of(ApplicationStatus status) => StatusNames.Code(status);

    public static ApplicationStatus ToStatus(string code) => StatusNames.Parse(code.Trim());

    public static string Of(Role role) => RoleCodes[role];

    public static Role ToRole(string code) =>
        RoleCodes.Where(p => p.Value == code.Trim()).Select(p => (Role?)p.Key).FirstOrDefault() ?? throw Unknown("роли", code);

    public static string Of(Multiplicity value) => value.ToString().ToUpperInvariant();

    public static Multiplicity ToMultiplicity(string code) => Enum.Parse<Multiplicity>(code.Trim(), ignoreCase: true);

    public static string Of(VisaType value) => value.ToString();

    public static VisaType ToVisaType(string code) => Enum.Parse<VisaType>(code.Trim());

    public static string Of(Sex value) => value.ToString();

    public static Sex ToSex(string code) => Enum.Parse<Sex>(code.Trim());

    public static string Of(VisaState value) => value == VisaState.Valid ? ValidState : CancelledState;

    public static VisaState ToState(string code) => code.Trim() switch
    {
        ValidState => VisaState.Valid,
        CancelledState => VisaState.Cancelled,
        _ => throw Unknown("состояния визы", code),
    };

    // A value that does not satisfy the CHECK constraints means damaged data, not a user error
    private static ArgumentException Unknown(string what, string code) =>
        new($"Неизвестный код {what} «{code.Trim()}» в базе данных.", nameof(code));
}
