namespace VisaUchet.Infrastructure.Tests;

public class SystemClockTests
{
    [Fact]
    public void Now_IsCurrentTime()
    {
        var before = DateTime.Now;

        var now = new SystemClock().Now;

        Assert.InRange(now, before, DateTime.Now);
    }

    [Fact]
    public void Today_IsCurrentDate()
    {
        IClock clock = new SystemClock();

        Assert.Equal(DateOnly.FromDateTime(DateTime.Now), clock.Today);
    }
}

public sealed class FileAppLogTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "visauchet-tests", Guid.NewGuid().ToString("N"));

    private string LogPath => Path.Combine(_directory, "logs", "test.log");

    public void Dispose()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    public void Constructor_EmptyPath_Throws(string path) => Assert.ThrowsAny<ArgumentException>(() => new FileAppLog(path));

    [Fact]
    public void Constructor_CreatesDirectory()
    {
        _ = new FileAppLog(LogPath);

        Assert.True(Directory.Exists(Path.GetDirectoryName(LogPath)));
    }

    [Fact]
    public void Info_AppendsLineWithLevel()
    {
        var log = new FileAppLog(LogPath);

        log.Info("Первое");
        log.Info("Второе");

        var lines = File.ReadAllLines(LogPath);
        Assert.Equal(2, lines.Length);
        Assert.Matches(@"^\d{4}-\d{2}-\d{2} \d{2}:\d{2}:\d{2} INFO Первое$", lines[0]);
    }

    [Fact]
    public void Error_WritesTypeAndMessageWithoutStackTrace()
    {
        var log = new FileAppLog(LogPath);
        Exception error;
        try
        {
            throw new InvalidOperationException("Сбой");
        }
        catch (InvalidOperationException ex)
        {
            error = ex;
        }

        log.Error("Операция", error);

        var line = Assert.Single(File.ReadAllLines(LogPath));
        Assert.EndsWith("ERROR Операция: InvalidOperationException: Сбой", line);
        Assert.DoesNotContain(" at ", line);
    }
}

public sealed class AppSettingsTests : IDisposable
{
    private readonly string _path = Path.Combine(Path.GetTempPath(), $"visauchet-settings-{Guid.NewGuid():N}.json");

    public void Dispose() => File.Delete(_path);

    private AppSettings LoadJson(string json)
    {
        File.WriteAllText(_path, json);
        return AppSettings.Load(_path);
    }

    [Fact]
    public void Constructor_HasDefaults()
    {
        var settings = new AppSettings();

        Assert.Equal("logs/visauchet.log", settings.LogFile);
        Assert.Equal(30, settings.IdleLogoutMinutes);
    }

    [Fact]
    public void Load_ValidFile_ReadsValues()
    {
        var settings = LoadJson("""{ "ConnectionString": "Server=.\\SQLEXPRESS", "IdleLogoutMinutes": 10 }""");

        Assert.Equal(@"Server=.\SQLEXPRESS", settings.ConnectionString);
        Assert.Equal(10, settings.IdleLogoutMinutes);
        Assert.Equal("logs/visauchet.log", settings.LogFile);
    }

    [Fact]
    public void Load_MissingFile_Throws() => Assert.Throws<FileNotFoundException>(() => AppSettings.Load(_path));

    [Theory]
    [InlineData("""{ "LogFile": "a.log" }""")]
    [InlineData("""{ "ConnectionString": " " }""")]
    [InlineData("""{ "ConnectionString": "x", "IdleLogoutMinutes": 0 }""")]
    [InlineData("null")]
    [InlineData("{ not json")]
    public void Load_WrongContent_ThrowsInvalidData(string json) => Assert.Throws<InvalidDataException>(() => LoadJson(json));
}
