using System.Collections;
using System.Data;
using System.Data.Common;

namespace VisaUchet.Infrastructure.Tests;

// Executed command as seen by the database: text, parameters and transaction
internal sealed record ExecutedCommand(string Text, IReadOnlyDictionary<string, object?> Parameters, IReadOnlyDictionary<string, DbType> Types, bool InTransaction)
{
    public object? this[string name] => Parameters[name];
}

// Scripted ADO.NET provider: returns prepared results in order and records every command
internal sealed class FakeDb : DbProviderFactory
{
    private readonly Queue<object?> _results = new();

    public List<ExecutedCommand> Commands { get; } = [];

    public List<FakeTransaction> Transactions { get; } = [];

    public List<FakeConnection> Connections { get; } = [];

    public bool ReturnNullConnection { get; set; }

    public DbConnectionFactory Factory() => new(this, "Server=fake");

    // DataTable – reader result, int – affected rows, other values – scalar result
    public FakeDb Returns(params object?[] results)
    {
        foreach (var result in results)
        {
            _results.Enqueue(result);
        }

        return this;
    }

    public static DataTable Table(string[] columns, params object?[][] rows)
    {
        var table = new DataTable();
        foreach (var column in columns)
        {
            table.Columns.Add(column, typeof(object));
        }

        foreach (var row in rows)
        {
            table.Rows.Add(row.Select(v => v ?? DBNull.Value).ToArray());
        }

        return table;
    }

    public override DbConnection? CreateConnection()
    {
        if (ReturnNullConnection)
        {
            return null;
        }

        var connection = new FakeConnection(this);
        Connections.Add(connection);
        return connection;
    }

    public override DbParameter CreateParameter() => new FakeParameter();

    internal object? Next(string kind) =>
        _results.Count > 0 ? _results.Dequeue() : throw new InvalidOperationException($"Нет подготовленного результата для {kind}.");

    internal void Record(FakeCommand command) => Commands.Add(new ExecutedCommand(
        command.CommandText,
        command.FakeParameters.ToDictionary(p => p.ParameterName, p => p.Value is DBNull ? null : p.Value),
        command.FakeParameters.ToDictionary(p => p.ParameterName, p => p.DbType),
        command.Transaction is not null));
}

internal sealed class FakeConnection(FakeDb db) : DbConnection
{
    private ConnectionState _state = ConnectionState.Closed;

    [System.Diagnostics.CodeAnalysis.AllowNull]
    public override string ConnectionString { get; set; } = string.Empty;

    public override string Database => "VisaUchet";

    public override string DataSource => "fake";

    public override string ServerVersion => "16.0";

    public override ConnectionState State => _state;

    public bool WasClosed { get; private set; }

    public override void ChangeDatabase(string databaseName) => throw new NotSupportedException();

    public override void Close()
    {
        _state = ConnectionState.Closed;
        WasClosed = true;
    }

    public override void Open() => _state = ConnectionState.Open;

    // Like real providers: disposing the connection closes it
    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            Close();
        }

        base.Dispose(disposing);
    }

    protected override DbTransaction BeginDbTransaction(IsolationLevel isolationLevel)
    {
        var transaction = new FakeTransaction(this, isolationLevel);
        db.Transactions.Add(transaction);
        return transaction;
    }

    protected override DbCommand CreateDbCommand() => new FakeCommand(db) { Connection = this };
}

internal sealed class FakeTransaction(DbConnection connection, IsolationLevel level) : DbTransaction
{
    public bool Committed { get; private set; }

    public bool RolledBack { get; private set; }

    public override IsolationLevel IsolationLevel => level;

    protected override DbConnection DbConnection => connection;

    public override void Commit() => Committed = true;

    public override void Rollback() => RolledBack = true;

    // Like real providers: a transaction disposed without Commit is rolled back
    protected override void Dispose(bool disposing)
    {
        if (!Committed)
        {
            RolledBack = true;
        }

        base.Dispose(disposing);
    }
}

internal sealed class FakeCommand(FakeDb db) : DbCommand
{
    private readonly FakeParameterCollection _parameters = new();

    [System.Diagnostics.CodeAnalysis.AllowNull]
    public override string CommandText { get; set; } = string.Empty;

    public override int CommandTimeout { get; set; }

    public override CommandType CommandType { get; set; }

    public override bool DesignTimeVisible { get; set; }

    public override UpdateRowSource UpdatedRowSource { get; set; }

    protected override DbConnection? DbConnection { get; set; }

    protected override DbParameterCollection DbParameterCollection => _parameters;

    protected override DbTransaction? DbTransaction { get; set; }

    internal IEnumerable<DbParameter> FakeParameters => _parameters.Items;

    // Commands of the fake run synchronously, nothing to cancel
    public override void Cancel() => _ = CommandText;

    public override int ExecuteNonQuery()
    {
        db.Record(this);
        return Convert.ToInt32(db.Next("ExecuteNonQuery"));
    }

    public override object? ExecuteScalar()
    {
        db.Record(this);
        return db.Next("ExecuteScalar");
    }

    // Prepared statements are not used by the fake
    public override void Prepare() => _ = CommandText;

    protected override DbParameter CreateDbParameter() => new FakeParameter();

    protected override DbDataReader ExecuteDbDataReader(CommandBehavior behavior)
    {
        db.Record(this);
        return db.Next("ExecuteReader") is DataTable table ? table.CreateDataReader() : throw new InvalidOperationException("Ожидалась таблица.");
    }
}

internal sealed class FakeParameter : DbParameter
{
    public override DbType DbType { get; set; } = DbType.String;

    public override ParameterDirection Direction { get; set; } = ParameterDirection.Input;

    public override bool IsNullable { get; set; }

    [System.Diagnostics.CodeAnalysis.AllowNull]
    public override string ParameterName { get; set; } = string.Empty;

    public override int Size { get; set; }

    [System.Diagnostics.CodeAnalysis.AllowNull]
    public override string SourceColumn { get; set; } = string.Empty;

    public override bool SourceColumnNullMapping { get; set; }

    public override object? Value { get; set; }

    public override void ResetDbType() => DbType = DbType.String;
}

internal sealed class FakeParameterCollection : DbParameterCollection
{
    internal List<DbParameter> Items { get; } = [];

    public override int Count => Items.Count;

    public override object SyncRoot => Items;

    public override int Add(object value)
    {
        Items.Add((DbParameter)value);
        return Items.Count - 1;
    }

    public override void AddRange(Array values)
    {
        foreach (var value in values)
        {
            Add(value!);
        }
    }

    public override void Clear() => Items.Clear();

    public override bool Contains(object value) => Items.Contains((DbParameter)value);

    public override bool Contains(string value) => IndexOf(value) >= 0;

    public override void CopyTo(Array array, int index) => ((ICollection)Items).CopyTo(array, index);

    public override IEnumerator GetEnumerator() => Items.GetEnumerator();

    public override int IndexOf(object value) => Items.IndexOf((DbParameter)value);

    public override int IndexOf(string parameterName) => Items.FindIndex(p => p.ParameterName == parameterName);

    public override void Insert(int index, object value) => Items.Insert(index, (DbParameter)value);

    public override void Remove(object value) => Items.Remove((DbParameter)value);

    public override void RemoveAt(int index) => Items.RemoveAt(index);

    public override void RemoveAt(string parameterName) => Items.RemoveAt(IndexOf(parameterName));

    protected override DbParameter GetParameter(int index) => Items[index];

    protected override DbParameter GetParameter(string parameterName) => Items[IndexOf(parameterName)];

    protected override void SetParameter(int index, DbParameter value) => Items[index] = value;

    protected override void SetParameter(string parameterName, DbParameter value) => Items[IndexOf(parameterName)] = value;
}
