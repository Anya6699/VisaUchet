using System.Data;

namespace VisaUchet.Infrastructure.Tests;

public class CodesTests
{
    [Fact]
    public void Status_EveryValue_RoundTrips() =>
        Assert.All(Enum.GetValues<ApplicationStatus>(), s => Assert.Equal(s, Codes.ToStatus(Codes.Of(s))));

    [Fact]
    public void Role_EveryValue_RoundTrips() => Assert.All(Enum.GetValues<Role>(), r => Assert.Equal(r, Codes.ToRole(Codes.Of(r))));

    [Fact]
    public void Multiplicity_EveryValue_RoundTrips() =>
        Assert.All(Enum.GetValues<Multiplicity>(), m => Assert.Equal(m, Codes.ToMultiplicity(Codes.Of(m))));

    [Fact]
    public void VisaType_EveryValue_RoundTrips() => Assert.All(Enum.GetValues<VisaType>(), t => Assert.Equal(t, Codes.ToVisaType(Codes.Of(t))));

    [Fact]
    public void Sex_EveryValue_RoundTrips() => Assert.All(Enum.GetValues<Sex>(), s => Assert.Equal(s, Codes.ToSex(Codes.Of(s))));

    [Fact]
    public void State_EveryValue_RoundTrips() => Assert.All(Enum.GetValues<VisaState>(), s => Assert.Equal(s, Codes.ToState(Codes.Of(s))));

    [Theory]
    [InlineData(Role.ConsulOfficer, "CONSUL_OFFICER")]
    [InlineData(Role.Admin, "ADMIN")]
    public void Of_Role_MatchesDatabaseCheck(Role role, string code) => Assert.Equal(code, Codes.Of(role));

    [Fact]
    public void Of_Multiplicity_IsUpperCase() => Assert.Equal("MULTIPLE", Codes.Of(Multiplicity.Multiple));

    [Fact]
    public void ToStatus_CodePaddedBySqlChar_IsTrimmed() => Assert.Equal(ApplicationStatus.Issued, Codes.ToStatus("ISSUED   "));

    [Fact]
    public void ToStatus_Unknown_Throws() => Assert.ThrowsAny<ArgumentException>(() => Codes.ToStatus("LOST"));

    [Fact]
    public void ToRole_Unknown_Throws() => Assert.ThrowsAny<ArgumentException>(() => Codes.ToRole("ROOT"));

    [Fact]
    public void ToState_Unknown_Throws() => Assert.ThrowsAny<ArgumentException>(() => Codes.ToState("EXPIRED"));

    [Fact]
    public void ToMultiplicity_Unknown_Throws() => Assert.ThrowsAny<ArgumentException>(() => Codes.ToMultiplicity("TRIPLE"));

    [Fact]
    public void ToVisaType_Unknown_Throws() => Assert.ThrowsAny<ArgumentException>(() => Codes.ToVisaType("A"));

    [Fact]
    public void ToSex_Unknown_Throws() => Assert.ThrowsAny<ArgumentException>(() => Codes.ToSex("X"));
}

public class DbTests
{
    private readonly FakeDb _db = new();

    [Fact]
    public void Command_SetsTextAndTransaction()
    {
        using var connection = _db.Factory().Open();
        using var transaction = connection.BeginTransaction();

        using var command = Db.Command(connection, "SELECT 1", transaction);

        Assert.Equal("SELECT 1", command.CommandText);
        Assert.Same(transaction, command.Transaction);
    }

    [Fact]
    public void With_Null_StoresDbNull()
    {
        using var command = Db.Command(_db.Factory().Open(), "X").With("@p", null);

        Assert.Equal(DBNull.Value, command.Parameters[0].Value);
    }

    [Fact]
    public void With_DateOnly_StoresDateTimeWithDateType()
    {
        using var command = Db.Command(_db.Factory().Open(), "X").With("@d", new DateOnly(2026, 11, 16));

        Assert.Equal(new DateTime(2026, 11, 16), command.Parameters[0].Value);
        Assert.Equal(DbType.Date, command.Parameters[0].DbType);
    }

    [Fact]
    public void With_ExplicitType_IsApplied()
    {
        using var command = Db.Command(_db.Factory().Open(), "X").With("@s", null, DbType.AnsiString);

        Assert.Equal(DbType.AnsiString, command.Parameters[0].DbType);
    }

    [Theory]
    [InlineData("SMI", "SMI%")]
    [InlineData("100%", "100[%]%")]
    [InlineData("A_B", "A[_]B%")]
    [InlineData("[X]", "[[]X]%")]
    public void LikePrefix_EscapesWildcards(string text, string expected) => Assert.Equal(expected, Db.LikePrefix(text));

    [Fact]
    public void ReaderHelpers_ReadTypedValues()
    {
        using var reader = FakeDb.Table(["D", "N", "S", "I"], [new DateTime(2026, 1, 2), null, "  ABC ", 5]).CreateDataReader();
        reader.Read();

        Assert.Equal(new DateOnly(2026, 1, 2), reader.GetDate("D"));
        Assert.Null(reader.GetNullableDate("N"));
        Assert.Equal(new DateOnly(2026, 1, 2), reader.GetNullableDate("D"));
        Assert.Null(reader.GetNullableString("N"));
        Assert.Equal("ABC", reader.Text("S"));
        Assert.Equal(5, reader.Get<int>("I"));
    }

    [Fact]
    public void ReaderHelpers_UnknownColumn_Throws()
    {
        using var reader = FakeDb.Table(["A"], [1]).CreateDataReader();
        reader.Read();

        Assert.ThrowsAny<ArgumentException>(() => reader.Text("B"));
    }
}

public class DbConnectionFactoryTests
{
    [Fact]
    public void Constructor_NullProvider_Throws() => Assert.Throws<ArgumentNullException>(() => new DbConnectionFactory(null!, "x"));

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    public void Constructor_EmptyConnectionString_Throws(string connectionString) =>
        Assert.ThrowsAny<ArgumentException>(() => new DbConnectionFactory(new FakeDb(), connectionString));

    [Fact]
    public void Open_ReturnsOpenConnectionWithString()
    {
        using var connection = new DbConnectionFactory(new FakeDb(), "Server=test").Open();

        Assert.Equal(ConnectionState.Open, connection.State);
        Assert.Equal("Server=test", connection.ConnectionString);
    }

    [Fact]
    public void Open_ProviderReturnsNull_Throws() =>
        Assert.Throws<InvalidOperationException>(() => new FakeDb { ReturnNullConnection = true }.Factory().Open());
}
