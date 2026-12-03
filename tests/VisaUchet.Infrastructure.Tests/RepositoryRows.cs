using System.Data;

namespace VisaUchet.Infrastructure.Tests;

// Result sets in the shape returned by the SQL queries of the repositories
internal static class RepositoryRows
{
    public static readonly DateTime Registered = new(2026, 11, 16, 10, 0, 0);

    private static readonly string[] ApplicationColumns =
    [
        "Application_Number", "Registration_Date", "Visa_Type", "Category", "Multiplicity", "Period_Start", "Period_End",
        "Stay_Days", "Is_Urgent", "Control_Date", "Applicant_Id", "Last_Name", "First_Name", "Birth_Date", "Sex",
        "Citizenship", "Passport_Number", "Passport_Expiry",
    ];

    private static readonly string[] HistoryColumns =
        ["History_Id", "Application_Number", "Old_Status", "New_Status", "Changed_At", "Employee_Login", "Comment"];

    private static readonly string[] VisaColumns =
    [
        "Visa_Number", "Application_Number", "Issue_Date", "Holder_Name", "Holder_Citizenship", "Visa_Type", "Category",
        "Multiplicity", "Valid_From", "Valid_To", "Stay_Days", "Fee", "Currency", "State", "Cancel_Date", "Cancel_Reason", "Issued_By",
    ];

    public static DataTable Applications(params string[] numbers) => FakeDb.Table(ApplicationColumns, numbers.Select(n => new object?[]
    {
        n + "  ", Registered, "C", "турызм", "SINGLE", new DateTime(2026, 12, 1), new DateTime(2026, 12, 14), 14, true,
        new DateTime(2026, 11, 18), 7, "SMITH  ", "JOHN", new DateTime(1990, 5, 1), "M", "GBR", "123456789", new DateTime(2031, 1, 1),
    }).ToArray());

    public static DataTable History(string number, params (int Id, string? Old, string New, int Hour)[] records) =>
        FakeDb.Table(HistoryColumns, records.Select(r => new object?[]
        {
            r.Id, number, r.Old, r.New, Registered.AddHours(r.Hour), "consul", r.Old is null ? null : "Комментарий",
        }).ToArray());

    public static DataTable Visa(string state = "VALID", DateTime? cancelDate = null, string? reason = null, string? application = "VZ-2026-000001") =>
        FakeDb.Table(VisaColumns, [
            "BLR0000101", application, new DateTime(2026, 11, 20), "SMITH JOHN", "GBR", "C", "турызм", "DOUBLE",
            new DateTime(2026, 12, 1), new DateTime(2026, 12, 10), 10, 60.00m, "EUR", state, cancelDate, reason, "consul",
        ]);

    public static DataTable Empty() => FakeDb.Table(["X"]);
}
