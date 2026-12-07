using Capstone_UI.Models;
using Capstone_UI.Services;
using Microsoft.Data.Sqlite;

namespace CapstoneUI.Tests;

[TestClass]
public sealed class DatabaseServiceTests : IDisposable
{
    private readonly string _dbPath;
    private readonly DatabaseService _db;

    // Fixed times so results are the same on every run
    private static readonly DateTime Start = new(2026, 11, 1, 12, 0, 0, DateTimeKind.Utc);

    // What GetLeaderboard shows for a play with no name (match GetLeaderboard's COALESCE text)
    private const string AnonymousName = "Anonymous";

    // Runs before EACH test: every test gets a brand-new, empty database file
    public DatabaseServiceTests()
    {
        _dbPath = Path.Combine(Path.GetTempPath(), $"test_{Guid.NewGuid()}.db");
        _db = new DatabaseService(_dbPath);
    }

    // Runs after EACH test: release the file and delete it
    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        File.Delete(_dbPath);
    }

    // ---------- Helpers ----------

    // Runs a query that returns one value.
    // Only used with SQL written in this file, never user input.
    private object? QueryScalar(string sql)
    {
        using var conn = new SqliteConnection($"Data Source={_dbPath}");
        conn.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = sql;
        return cmd.ExecuteScalar();
    }

    private long CountRows(string table) => (long)QueryScalar($"SELECT COUNT(*) FROM {table}")!;

    // A SQL NULL comes back as DBNull.Value, not C# null
    private static bool IsSqlNull(object? value) => value is null or DBNull;

    // Saves one play the way the kiosk does: a session, the play, and a visitor row only if a name was given
    private int SavePlay(int gameId, string? name, int? score = null,
                         string outcome = PlayOutcome.Completed, int seconds = 10, bool? isAdult = true)
    {
        int sessionId = _db.CreateSession(Start, name is null ? null : isAdult);
        _db.InsertGameData(sessionId, gameId, outcome, score, Start, Start.AddSeconds(seconds));
        if (name is not null)
            _db.InsertVisitor(sessionId, name);
        return sessionId;
    }

    // ---------- CreateSession ----------

    [TestMethod]
    public void CreateSession_ReturnsIncreasingIds()
    {
        int first = _db.CreateSession(Start, true);
        int second = _db.CreateSession(Start, false);

        Assert.AreEqual(1, first);
        Assert.AreEqual(2, second);
    }

    [TestMethod]
    public void CreateSession_SavesAdultFlag()
    {
        int id = _db.CreateSession(Start, true);

        Assert.AreEqual(1L, (long)QueryScalar($"SELECT is_adult FROM sessions WHERE id = {id}")!);
    }

    [TestMethod]
    public void CreateSession_SkippedSurvey_SavesNullAdultFlag()
    {
        int id = _db.CreateSession(Start, null);

        Assert.IsTrue(IsSqlNull(QueryScalar($"SELECT is_adult FROM sessions WHERE id = {id}")));
    }

    // ---------- InsertVisitor ----------

    [TestMethod]
    public void InsertVisitor_SavesNameLinkedToSession()
    {
        int sessionId = _db.CreateSession(Start, true);

        _db.InsertVisitor(sessionId, "Alice");

        Assert.AreEqual("Alice", (string?)QueryScalar($"SELECT name FROM visitors WHERE session_id = {sessionId}"));
    }

    [TestMethod]
    public void InsertVisitor_SecondVisitorForSameSession_Throws()
    {
        int sessionId = _db.CreateSession(Start, true);
        _db.InsertVisitor(sessionId, "Alice");

        Assert.ThrowsExactly<SqliteException>(() => _db.InsertVisitor(sessionId, "Bob"));
    }

    [TestMethod]
    public void InsertVisitor_NameLongerThan15Characters_Throws()
    {
        int sessionId = _db.CreateSession(Start, true);

        Assert.ThrowsExactly<SqliteException>(() => _db.InsertVisitor(sessionId, "ABCDEFGHIJKLMNOP"));
    }

    [TestMethod]
    public void InsertVisitor_WithUnknownSession_Throws()
    {
        Assert.ThrowsExactly<SqliteException>(() => _db.InsertVisitor(9999, "Alice"));
    }

    // ---------- InsertGameData ----------

    [TestMethod]
    public void InsertGameData_SavesOneRow()
    {
        _db.EnsureGame(1, "Test Game");

        SavePlay(1, "Alice");

        Assert.AreEqual(1L, CountRows("game_data"));
    }

    [TestMethod]
    public void InsertGameData_CalculatesTimePlayedFromStartAndEnd()
    {
        _db.EnsureGame(1, "Test Game");

        SavePlay(1, "Alice", seconds: 42);

        Assert.AreEqual(42L, (long)QueryScalar("SELECT time_played FROM game_data")!);
    }

    [TestMethod]
    public void InsertGameData_SavesOutcome()
    {
        _db.EnsureGame(1, "Test Game");

        SavePlay(1, "Alice", outcome: PlayOutcome.EarlyExit);

        Assert.AreEqual(PlayOutcome.EarlyExit, (string?)QueryScalar("SELECT outcome FROM game_data"));
    }

    [TestMethod]
    public void InsertGameData_InvalidOutcome_Throws()
    {
        _db.EnsureGame(1, "Test Game");
        int sessionId = _db.CreateSession(Start, true);

        Assert.ThrowsExactly<SqliteException>(() =>
            _db.InsertGameData(sessionId, 1, "crashed", null, Start, Start.AddSeconds(10)));
    }

    [TestMethod]
    public void InsertGameData_NoScore_SavesNull()
    {
        _db.EnsureGame(1, "Test Game");

        SavePlay(1, "Alice", score: null);

        Assert.IsTrue(IsSqlNull(QueryScalar("SELECT score FROM game_data")));
    }

    [TestMethod]
    public void InsertGameData_WithUnknownSession_Throws()
    {
        _db.EnsureGame(1, "Test Game");

        Assert.ThrowsExactly<SqliteException>(() =>
            _db.InsertGameData(9999, 1, PlayOutcome.Completed, null, Start, Start.AddSeconds(10)));
    }

    [TestMethod]
    public void InsertGameData_WithUnknownGame_Throws()
    {
        int sessionId = _db.CreateSession(Start, true);

        Assert.ThrowsExactly<SqliteException>(() =>
            _db.InsertGameData(sessionId, 9999, PlayOutcome.Completed, null, Start, Start.AddSeconds(10)));
    }

    [TestMethod]
    public void SkippedSurvey_StillSavesPlay_WithoutVisitor()
    {
        _db.EnsureGame(1, "Test Game");

        SavePlay(1, name: null);

        Assert.AreEqual(1L, CountRows("game_data"));
        Assert.AreEqual(0L, CountRows("visitors"));
    }

    // ---------- Retention: personal data vs. anonymous history ----------

    [TestMethod]
    public void DeletingVisitors_KeepsSessionsAndGameData()
    {
        _db.EnsureGame(1, "Test Game");
        SavePlay(1, "Alice");
        SavePlay(1, "Bob");

        QueryScalar("DELETE FROM visitors"); // what the 2-month cleanup will do

        Assert.AreEqual(0L, CountRows("visitors"));
        Assert.AreEqual(2L, CountRows("sessions"));
        Assert.AreEqual(2L, CountRows("game_data"));
    }

    [TestMethod]
    public void DeletingVisitors_KeepsAdultFlagOnSession()
    {
        _db.EnsureGame(1, "Test Game");
        int sessionId = SavePlay(1, "Alice", isAdult: true);

        QueryScalar("DELETE FROM visitors");

        Assert.AreEqual(1L, (long)QueryScalar($"SELECT is_adult FROM sessions WHERE id = {sessionId}")!);
    }

    // ---------- EnsureGame ----------

    [TestMethod]
    public void EnsureGame_CalledTwice_AddsOnlyOneRow()
    {
        _db.EnsureGame(1, "Test Game");
        _db.EnsureGame(1, "Test Game");

        Assert.AreEqual(1L, CountRows("games"));
    }

    [TestMethod]
    public void EnsureGame_SavesName()
    {
        _db.EnsureGame(1, "Test Game");

        Assert.AreEqual("Test Game", (string?)QueryScalar("SELECT name FROM games WHERE id = 1"));
    }

    [TestMethod]
    public void EnsureGame_NewGameIsEnabled()
    {
        _db.EnsureGame(1, "Test Game");

        Assert.IsTrue(_db.GetEnabledGameIds().Contains(1));
    }

    [TestMethod]
    public void EnsureGame_DoesNotReEnableADisabledGame()
    {
        _db.EnsureGame(1, "Test Game");
        _db.SetGameEnabled(1, false);

        _db.EnsureGame(1, "Test Game"); // runs again on the next page load

        Assert.IsFalse(_db.GetEnabledGameIds().Contains(1));
    }

    // ---------- InsertGame ----------

    [TestMethod]
    public void InsertGame_AfterDefaultGames_ReturnsNextId()
    {
        _db.EnsureGame(1, "Game 1");
        _db.EnsureGame(2, "Game 2");
        _db.EnsureGame(3, "Game 3");
        _db.EnsureGame(4, "Game 4");

        int newId = _db.InsertGame("Added Game");

        Assert.AreEqual(5, newId);
    }

    [TestMethod]
    public void InsertGame_SavesName()
    {
        int id = _db.InsertGame("Added Game");

        Assert.AreEqual("Added Game", (string?)QueryScalar($"SELECT name FROM games WHERE id = {id}"));
    }

    [TestMethod]
    public void InsertGame_NewGameIsDisabled()
    {
        int id = _db.InsertGame("Added Game");

        Assert.IsFalse(_db.GetEnabledGameIds().Contains(id));
    }

    [TestMethod]
    public void InsertGame_SavesCategory()
    {
        int id = _db.InsertGame("Added Game", "Water Safety");

        Assert.AreEqual("Water Safety", (string?)QueryScalar($"SELECT educational_category FROM games WHERE id = {id}"));
    }

    // ---------- Enable / disable ----------

    [TestMethod]
    public void SetGameEnabled_TurnsGameOnAndOff()
    {
        int id = _db.InsertGame("Added Game");

        _db.SetGameEnabled(id, true);
        Assert.IsTrue(_db.GetEnabledGameIds().Contains(id));

        _db.SetGameEnabled(id, false);
        Assert.IsFalse(_db.GetEnabledGameIds().Contains(id));
    }

    [TestMethod]
    public void GetEnabledGameIds_OnlyReturnsEnabledGames()
    {
        _db.EnsureGame(1, "Enabled Game");
        int disabledId = _db.InsertGame("Disabled Game");

        var ids = _db.GetEnabledGameIds();

        Assert.AreEqual(1, ids.Count);
        Assert.IsTrue(ids.Contains(1));
        Assert.IsFalse(ids.Contains(disabledId));
    }

    // ---------- Error tracking ----------

    [TestMethod]
    public void LogGameError_SavesRow()
    {
        _db.EnsureGame(1, "Test Game");

        _db.LogGameError(1, GameErrorType.Crash, "Exit code 1");

        Assert.AreEqual(1L, CountRows("game_errors"));
        Assert.AreEqual(GameErrorType.Crash, (string?)QueryScalar("SELECT error_type FROM game_errors"));
    }

    [TestMethod]
    public void LogGameError_WithUnknownGame_Throws()
    {
        Assert.ThrowsExactly<SqliteException>(() => _db.LogGameError(9999, GameErrorType.Crash, null));
    }

    [TestMethod]
    public void GetErrorSummary_CountsOnlyRecentErrors()
    {
        _db.EnsureGame(1, "Test Game");
        // One old error (outside the window) plus two new ones
        QueryScalar("INSERT INTO game_errors (game_id, error_type, occurred_at) VALUES (1, 'CRASH', '2020-01-01T00:00:00.0000000Z')");
        _db.LogGameError(1, GameErrorType.Crash, null);
        _db.LogGameError(1, GameErrorType.QuickExit, null);

        var summary = _db.GetErrorSummary(DateTime.UtcNow.AddDays(-7));

        Assert.AreEqual(2, summary[1].RecentErrors);
    }

    [TestMethod]
    public void GetErrorSummary_LastErrorIsTheMostRecent()
    {
        _db.EnsureGame(1, "Test Game");
        QueryScalar("INSERT INTO game_errors (game_id, error_type, occurred_at) VALUES (1, 'CRASH', '2020-01-01T00:00:00.0000000Z')");
        _db.LogGameError(1, GameErrorType.Crash, null);

        var summary = _db.GetErrorSummary(DateTime.UtcNow.AddDays(-7));

        Assert.IsTrue(summary[1].LastErrorUtc > DateTime.UtcNow.AddMinutes(-5));
    }

    [TestMethod]
    public void GetErrorSummary_GameWithNoErrors_IsNotIncluded()
    {
        _db.EnsureGame(1, "Has Errors");
        _db.EnsureGame(2, "No Errors");
        _db.LogGameError(1, GameErrorType.Crash, null);

        var summary = _db.GetErrorSummary(DateTime.UtcNow.AddDays(-7));

        Assert.IsTrue(summary.ContainsKey(1));
        Assert.IsFalse(summary.ContainsKey(2));
    }

    // ---------- Old placeholder scores ----------

    [TestMethod]
    public void Startup_ClearsOldPlaceholderZeroScores_Once()
    {
        _db.EnsureGame(1, "Test Game");
        int sessionId = _db.CreateSession(Start, true);

        // Simulate a database from before scores existed: placeholder 0 and user_version not set yet
        QueryScalar($"""
            INSERT INTO game_data (session_id, game_id, outcome, score, started_at, ended_at, time_played)
            VALUES ({sessionId}, 1, 'completed', 0, 'x', 'x', 10)
            """);
        QueryScalar("PRAGMA user_version = 0");

        new DatabaseService(_dbPath); // App starts: placeholder 0 becomes "no score"
        Assert.IsNull(_db.GetLeaderboard(1)[0].Score);

        SavePlay(1, "Alice", score: 0); // A real score of 0 saved after the cleanup
        new DatabaseService(_dbPath);   // Next startup must not clear it

        Assert.AreEqual(1L, (long)QueryScalar("SELECT COUNT(*) FROM game_data WHERE score = 0")!);
    }

    // ---------- GetLeaderboard ----------

    [TestMethod]
    public void GetLeaderboard_NoPlays_ReturnsEmpty()
    {
        _db.EnsureGame(1, "Test Game");

        Assert.AreEqual(0, _db.GetLeaderboard(1).Count);
    }

    [TestMethod]
    public void GetLeaderboard_OnlyIncludesSelectedGame()
    {
        _db.EnsureGame(1, "Game 1");
        _db.EnsureGame(2, "Game 2");
        SavePlay(1, "Alice");
        SavePlay(2, "Bob");

        var leaderboard = _db.GetLeaderboard(1);

        Assert.AreEqual(1, leaderboard.Count);
        Assert.AreEqual("Alice", leaderboard[0].Username);
    }

    [TestMethod]
    public void GetLeaderboard_RespectsLimitAndNumbersRanks()
    {
        _db.EnsureGame(1, "Test Game");
        for (int i = 0; i < 7; i++)
            SavePlay(1, $"Player {i}", score: 0);

        var leaderboard = _db.GetLeaderboard(1, 5);

        Assert.AreEqual(5, leaderboard.Count);
        Assert.AreEqual(1, leaderboard[0].Rank);
        Assert.AreEqual(5, leaderboard[4].Rank);
    }

    [TestMethod]
    public void GetLeaderboard_HighestScoreFirst()
    {
        _db.EnsureGame(1, "Test Game");
        SavePlay(1, "Low", score: 10);
        SavePlay(1, "High", score: 90);

        Assert.AreEqual("High", _db.GetLeaderboard(1)[0].Username);
    }

    [TestMethod]
    public void GetLeaderboard_NoScore_DisplaysAffirmation()
    {
        _db.EnsureGame(1, "Test Game");
        SavePlay(1, "Alice", score: null);

        CollectionAssert.Contains(LeaderboardEntry.Affirmations, _db.GetLeaderboard(1)[0].DisplayScore);
    }

    [TestMethod]
    public void GetLeaderboard_NoScore_SamePlayerGetsSameAffirmationEachTime()
    {
        _db.EnsureGame(1, "Test Game");
        SavePlay(1, "Alice", score: null);

        Assert.AreEqual(_db.GetLeaderboard(1)[0].DisplayScore, _db.GetLeaderboard(1)[0].DisplayScore);
    }

    [TestMethod]
    public void GetLeaderboard_NoScoreOnScoreboardGame_DisplaysDidNotFinish()
    {
        _db.EnsureGame(1, "Test Game");
        SavePlay(1, "Alice", score: null);

        var entry = _db.GetLeaderboard(1)[0];
        entry.GameHasScoreboard = true;

        Assert.AreEqual("Did Not Finish :(", entry.DisplayScore);
    }

    [TestMethod]
    public void GetLeaderboard_WithScore_DisplaysScore()
    {
        _db.EnsureGame(1, "Test Game");
        SavePlay(1, "Alice", score: 1500);

        Assert.AreEqual("Score: " + 1500.ToString("N0"), _db.GetLeaderboard(1)[0].DisplayScore);
    }

    [TestMethod]
    public void GetLeaderboard_PlaysWithoutScore_SortAfterScoredPlays()
    {
        _db.EnsureGame(1, "Test Game");
        SavePlay(1, "Scored", score: 5);
        SavePlay(1, "NoScore", score: null);

        Assert.AreEqual("Scored", _db.GetLeaderboard(1)[0].Username);
    }

    [TestMethod]
    public void GetLeaderboard_SkippedSurvey_ShowsAnonymous()
    {
        _db.EnsureGame(1, "Test Game");
        SavePlay(1, name: null, score: 10);

        Assert.AreEqual(AnonymousName, _db.GetLeaderboard(1)[0].Username);
    }

    [TestMethod]
    public void GetLeaderboard_AfterNamesDeleted_KeepsPlaysAsAnonymous()
    {
        _db.EnsureGame(1, "Test Game");
        SavePlay(1, "Alice", score: 10);

        QueryScalar("DELETE FROM visitors"); // 2-month cleanup

        var leaderboard = _db.GetLeaderboard(1);
        Assert.AreEqual(1, leaderboard.Count);
        Assert.AreEqual(AnonymousName, leaderboard[0].Username);
    }

    [TestMethod]
    public void SetLeaderboardEntryHidden_RemovesEntryFromPublicLeaderboard()
    {
        _db.EnsureGame(1, "Test Game");
        SavePlay(1, "Alice", score: 100);

        var entry = _db.GetLeaderboard(1)[0];
        _db.SetLeaderboardEntryHidden(entry.GameDataId, true);

        Assert.AreEqual(0, _db.GetLeaderboard(1).Count);
        Assert.AreEqual(1L, CountRows("game_data"));
    }

    [TestMethod]
    public void GetLeaderboardForManagement_IncludesHiddenEntries()
    {
        _db.EnsureGame(1, "Test Game");
        SavePlay(1, "Alice", score: 100);

        var entry = _db.GetLeaderboard(1)[0];
        _db.SetLeaderboardEntryHidden(entry.GameDataId, true);

        var managementEntries = _db.GetLeaderboardForManagement(1);

        Assert.AreEqual(1, managementEntries.Count);
        Assert.IsTrue(managementEntries[0].IsHidden);
        Assert.AreEqual("Alice", managementEntries[0].Username);
    }

    [TestMethod]
    public void RestoreLeaderboardEntry_ReturnsEntryToPublicLeaderboard()
    {
        _db.EnsureGame(1, "Test Game");
        SavePlay(1, "Alice", score: 100);

        var entry = _db.GetLeaderboard(1)[0];
        _db.SetLeaderboardEntryHidden(entry.GameDataId, true);
        _db.SetLeaderboardEntryHidden(entry.GameDataId, false);

        Assert.AreEqual(1, _db.GetLeaderboard(1).Count);
    }

    [TestMethod]
    public void RealAnalytics_UsesStoredGameplayRows()
    {
        _db.EnsureGame(1, "Water Game", "Water Safety");

        int firstSession = _db.CreateSession(Start, true);
        _db.InsertVisitor(firstSession, "Alice");
        _db.InsertGameData(
            firstSession,
            1,
            PlayOutcome.Completed,
            100,
            Start,
            Start.AddSeconds(120));

        int secondSession = _db.CreateSession(Start.AddMinutes(10), false);
        _db.InsertVisitor(secondSession, "Bob");
        _db.InsertGameData(
            secondSession,
            1,
            PlayOutcome.EarlyExit,
            50,
            Start.AddMinutes(10),
            Start.AddMinutes(11));

        DateTime periodStart = new(2026, 11, 1, 0, 0, 0, DateTimeKind.Utc);
        DateTime periodEnd = new(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc);

        DashboardSummary dashboard = _db.GetDashboardSummary(periodStart, periodEnd);
        Assert.AreEqual(2, dashboard.TotalSessions);
        Assert.AreEqual("Water Game", dashboard.MostPopularGame);
        Assert.AreEqual(90.0, dashboard.AveragePlaytimeSeconds, 0.001);
        Assert.AreEqual(0.5, dashboard.CompletionRate, 0.001);

        var popularity = _db.GetGamePopularity(periodStart, periodEnd);
        Assert.AreEqual(1, popularity.Count);
        Assert.AreEqual(2, popularity[0].SessionCount);

        var categories = _db.GetCategoryUsage(periodStart, periodEnd);
        var waterSafety = categories.Single(item => item.CategoryName == "Water Safety");
        Assert.AreEqual(2, waterSafety.SessionCount);
        StringAssert.Contains(waterSafety.GamesDisplay, "Water Game");

        GameDetailSummary details = _db.GetGameDetails(
            1,
            "Water Game",
            periodStart,
            periodEnd);

        Assert.AreEqual(2, details.TotalSessions);
        Assert.AreEqual(1, details.Completed);
        Assert.AreEqual(1, details.Abandoned);
        Assert.AreEqual(0.5, details.CompletionRate, 0.001);
        Assert.AreEqual(100, details.BestScore);
    }


    [TestMethod]
    public void GetGameIdByName_ReusesHistoricalGameIgnoringCase()
    {
        int originalId = _db.InsertGame(
            "Boat Safety",
            "Water Safety");

        int? reusedId = _db.GetGameIdByName("boat safety");

        Assert.AreEqual(originalId, reusedId);
    }

}
