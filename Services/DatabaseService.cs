using System;
using System.IO;
using System.Windows.Media;
using Microsoft.Data.Sqlite;
using System.Collections.Generic;
using Capstone_UI.Models;
using System.Globalization;
using System.Linq;

namespace Capstone_UI.Services;

public record GameErrorSummary(int RecentErrors, DateTime LastErrorUtc);

public static class PlayOutcome
{
    public const string Completed = "completed";
    public const string EarlyExit = "early_exit";
    public const string Timeout = "timeout";
    public const string Crash = "crash";
    public const string Unknown = "unknown";
}

public static class GameErrorType
{
    public const string NotFound     = "NOT_FOUND";
    public const string LaunchFailed = "LAUNCH_FAILED";
    public const string Crash        = "CRASH";
    public const string QuickExit    = "QUICK_EXIT";
}

public class DatabaseService
{

    private readonly string _connectionString;
    
    private static string ToDbTime(DateTime time) => time.ToUniversalTime().ToString("O");
    public DatabaseService(string? dbPath = null)
    {
        if (dbPath == null)
        {
            string folder = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CapstoneUI");
            Directory.CreateDirectory(folder);
            dbPath = Path.Combine(folder, "gamehub.db");
        }

        _connectionString = $"Data Source={dbPath};Foreign Keys=True";
        CreateTables();
    }

       private void CreateTables()
    {
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();
        using var cmd = conn.CreateCommand();

        // Stop with a clear message if this file is from before the sessions/visitors redesign
        cmd.CommandText = "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = 'users';";
        if (Convert.ToInt32(cmd.ExecuteScalar()) > 0)
            throw new InvalidOperationException(
                $"gamehub.db uses the old table layout. Delete this file and restart the app:\n{conn.DataSource}");

        cmd.CommandText = """
            CREATE TABLE IF NOT EXISTS sessions (
                id          INTEGER PRIMARY KEY AUTOINCREMENT,
                started_at  TEXT    NOT NULL,                          -- UTC
                is_adult    INTEGER CHECK (is_adult IN (0, 1))         -- NULL if the survey was skipped
            );

            CREATE TABLE IF NOT EXISTS visitors (
                id          INTEGER PRIMARY KEY AUTOINCREMENT,
                session_id  INTEGER NOT NULL UNIQUE REFERENCES sessions(id),
                name        TEXT    NOT NULL CHECK (length(name) <= 15),
                created_at  TEXT    NOT NULL                           -- UTC; deleted after 2 months
            );

            CREATE TABLE IF NOT EXISTS games (
                id                    INTEGER PRIMARY KEY AUTOINCREMENT,
                name                  TEXT    NOT NULL,
                is_enabled            INTEGER NOT NULL DEFAULT 0 CHECK (is_enabled IN (0, 1)),
                educational_category  TEXT
            );

            CREATE TABLE IF NOT EXISTS game_data (
                id           INTEGER PRIMARY KEY AUTOINCREMENT,
                session_id   INTEGER NOT NULL REFERENCES sessions(id),
                game_id      INTEGER NOT NULL REFERENCES games(id),
                outcome TEXT NOT NULL CHECK (outcome IN ('completed', 'early_exit', 'timeout', 'crash', 'unknown')),
                score        INTEGER,                                  -- NULL if the game has no scoreboard
                started_at   TEXT    NOT NULL,                         -- UTC
                ended_at     TEXT    NOT NULL,                         -- UTC
                time_played        INTEGER NOT NULL,                         -- seconds
                leaderboard_hidden INTEGER NOT NULL DEFAULT 0 CHECK (leaderboard_hidden IN (0, 1))
            );

            CREATE TABLE IF NOT EXISTS game_errors (
                id           INTEGER PRIMARY KEY AUTOINCREMENT,
                game_id      INTEGER NOT NULL REFERENCES games(id),
                error_type   TEXT    NOT NULL,                         -- NOT_FOUND, LAUNCH_FAILED, CRASH, QUICK_EXIT
                details      TEXT,
                occurred_at  TEXT    NOT NULL                          -- UTC
            );

            CREATE INDEX IF NOT EXISTS ix_visitors_created_at   ON visitors (created_at);
            CREATE INDEX IF NOT EXISTS ix_game_data_game_time   ON game_data (game_id, started_at);
            CREATE INDEX IF NOT EXISTS ix_game_errors_game_time ON game_errors (game_id, occurred_at);
            """;
        cmd.ExecuteNonQuery();

        EnsureLeaderboardModerationColumn(conn);

        // One-time cleanup: before games could report scores, every play was saved with a placeholder score of 0.
        // Clear those so they show "Good Job!" instead of 0. user_version marks that this has already run.
        cmd.CommandText = "PRAGMA user_version;";
        if (Convert.ToInt32(cmd.ExecuteScalar()) < 1)
        {
            cmd.CommandText = """
                              UPDATE game_data SET score = NULL WHERE score = 0;
                              PRAGMA user_version = 1;
                              """;
            cmd.ExecuteNonQuery();
        }
        EnsureExpandedPlayOutcomes(conn);
    }


    private static void EnsureLeaderboardModerationColumn(SqliteConnection conn)
    {
        using var check = conn.CreateCommand();
        check.CommandText = "PRAGMA table_info(game_data);";

        bool hasColumn = false;
        using (var reader = check.ExecuteReader())
        {
            while (reader.Read())
            {
                if (reader.GetString(1).Equals("leaderboard_hidden", StringComparison.OrdinalIgnoreCase))
                {
                    hasColumn = true;
                    break;
                }
            }
        }

        if (hasColumn)
            return;

        using var alter = conn.CreateCommand();
        alter.CommandText = """
                            ALTER TABLE game_data
                            ADD COLUMN leaderboard_hidden INTEGER NOT NULL DEFAULT 0
                            CHECK (leaderboard_hidden IN (0, 1));
                            """;
        alter.ExecuteNonQuery();
    }
    private static void EnsureExpandedPlayOutcomes(SqliteConnection conn)
    {
        using var check = conn.CreateCommand();
        check.CommandText = "PRAGMA user_version;";

        if (Convert.ToInt32(check.ExecuteScalar()) >= 2)
            return;

        using var transaction = conn.BeginTransaction();
        using var cmd = conn.CreateCommand();

        cmd.Transaction = transaction;

        cmd.CommandText = """
        CREATE TABLE game_data_new (
            id INTEGER PRIMARY KEY AUTOINCREMENT,
            session_id INTEGER NOT NULL REFERENCES sessions(id),
            game_id INTEGER NOT NULL REFERENCES games(id),
            outcome TEXT NOT NULL CHECK (
                outcome IN (
                    'completed',
                    'early_exit',
                    'timeout',
                    'crash',
                    'unknown'
                )
            ),
            score INTEGER,
            started_at TEXT NOT NULL,
            ended_at TEXT NOT NULL,
            time_played INTEGER NOT NULL,
            leaderboard_hidden INTEGER NOT NULL DEFAULT 0
                CHECK (leaderboard_hidden IN (0, 1))
        );

        INSERT INTO game_data_new (
            id,
            session_id,
            game_id,
            outcome,
            score,
            started_at,
            ended_at,
            time_played,
            leaderboard_hidden
        )
        SELECT
            id,
            session_id,
            game_id,
            outcome,
            score,
            started_at,
            ended_at,
            time_played,
            leaderboard_hidden
        FROM game_data;

        UPDATE sqlite_sequence
        SET seq = MAX(seq, COALESCE(
            (SELECT seq FROM sqlite_sequence
             WHERE name = 'game_data'), 0))
        WHERE name = 'game_data_new';

        INSERT INTO sqlite_sequence (name, seq)
        SELECT 'game_data_new', seq
        FROM sqlite_sequence
        WHERE name = 'game_data'
          AND NOT EXISTS (
              SELECT 1 FROM sqlite_sequence
              WHERE name = 'game_data_new'
          );

        DROP TABLE game_data;

        ALTER TABLE game_data_new RENAME TO game_data;

        CREATE INDEX ix_game_data_game_time
            ON game_data (game_id, started_at);

        PRAGMA user_version = 2;
        """;

        cmd.ExecuteNonQuery();
        transaction.Commit();
    }

    //saves one play. time_played is worked out from the start and end times.
    //outcome must be one of the PlayOutcome constants.
    public void InsertGameData(int sessionId, int gameId, string outcome, int? score,
        DateTime startedAtUtc, DateTime endedAtUtc)
    {
        int timePlayedSeconds = Math.Max(0, (int)(endedAtUtc - startedAtUtc).TotalSeconds);
 
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();
 
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
                          INSERT INTO game_data (session_id, game_id, outcome, score, started_at, ended_at, time_played)
                          VALUES ($sessionId, $gameId, $outcome, $score, $startedAt, $endedAt, $timePlayed);
                          """;
        cmd.Parameters.AddWithValue("$sessionId", sessionId);
        cmd.Parameters.AddWithValue("$gameId", gameId);
        cmd.Parameters.AddWithValue("$outcome", outcome);
        cmd.Parameters.AddWithValue("$score", score is null ? DBNull.Value : (object)score.Value);
        cmd.Parameters.AddWithValue("$startedAt", ToDbTime(startedAtUtc));
        cmd.Parameters.AddWithValue("$endedAt", ToDbTime(endedAtUtc));
        cmd.Parameters.AddWithValue("$timePlayed", timePlayedSeconds);
 
        cmd.ExecuteNonQuery();
    }


    //adds a game from the kiosk list if it isn't in the database yet, as ENABLED.
    //games that already exist are left alone (including their enabled/disabled setting).
    public void EnsureGame(int id, string name, string? category = null)
    {
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();
 
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
                          INSERT INTO games (id, name, is_enabled, educational_category)
                          VALUES ($id, $name, 1, $category)
                          ON CONFLICT(id) DO UPDATE SET
                              name = excluded.name,
                              educational_category = COALESCE(excluded.educational_category, games.educational_category);
                          """;
        cmd.Parameters.AddWithValue("$id", id);
        cmd.Parameters.AddWithValue("$name", name);
        cmd.Parameters.AddWithValue("$category", (object?)category ?? DBNull.Value);
 
        cmd.ExecuteNonQuery();
    }


    // Returns the oldest database ID for a game title, ignoring case.
    // Used when a Ranger re-adds a previously removed game so its historical analytics
    // can stay connected to the same game identity.
    public int? GetGameIdByName(string name)
    {
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
                          SELECT id
                          FROM games
                          WHERE name = $name COLLATE NOCASE
                          ORDER BY id
                          LIMIT 1;
                          """;
        cmd.Parameters.AddWithValue("$name", name);

        object? result = cmd.ExecuteScalar();

        if (result == null || result == DBNull.Value)
        {
            return null;
        }

        return Convert.ToInt32(result);
    }


    //adds a NEW game (from Ranger Tools). It starts disabled (the column's DEFAULT 0).
    //returns the new game id.
    public int InsertGame(string name, string? category = null)
    {
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();
 
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
                          INSERT INTO games (name, educational_category)
                          VALUES ($name, $category)
                          RETURNING id;
                          """;
        cmd.Parameters.AddWithValue("$name", name);
        cmd.Parameters.AddWithValue("$category", (object?)category ?? DBNull.Value);
 
        return Convert.ToInt32(cmd.ExecuteScalar());
    }

    //ids of every enabled game
    public HashSet<int> GetEnabledGameIds()
    {
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();
 
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT id FROM games WHERE is_enabled = 1;";
 
        var ids = new HashSet<int>();
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
            ids.Add(reader.GetInt32(0));
        return ids;
    }

    //turns a game on or off for visitors (Ranger Tools).
    public void SetGameEnabled(int gameId, bool enabled)
    {
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();
 
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "UPDATE games SET is_enabled = $enabled WHERE id = $id;";
        cmd.Parameters.AddWithValue("$enabled", enabled ? 1 : 0);
        cmd.Parameters.AddWithValue("$id", gameId);
 
        cmd.ExecuteNonQuery();
    }


        public int GetTotalSessions()
    {
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT COUNT(*) FROM game_data;";

        return Convert.ToInt32(cmd.ExecuteScalar());
    }

    public double GetAverageSessionDuration()
    {
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT COALESCE(AVG(time_played), 0) FROM game_data;";

        return Convert.ToDouble(cmd.ExecuteScalar());
    }

    public int GetAdultSessionCount()
    {
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
                          SELECT COUNT(*)
                          FROM game_data gd
                          JOIN sessions s ON gd.session_id = s.id
                          WHERE s.is_adult = 1;
                          """;

        return Convert.ToInt32(cmd.ExecuteScalar());
    }

    public int GetUnder18SessionCount()
    {
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
                          SELECT COUNT(*)
                          FROM game_data gd
                          JOIN sessions s ON gd.session_id = s.id
                          WHERE s.is_adult = 0;
                          """;

        return Convert.ToInt32(cmd.ExecuteScalar());
    }

    // Plays where the visitor skipped the survey, so adult/under 18 isn't known.
    // Adult + Under 18 + this = total plays.
    public int GetUnknownAgeSessionCount()
    {
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
                          SELECT COUNT(*)
                          FROM game_data gd
                          JOIN sessions s ON gd.session_id = s.id
                          WHERE s.is_adult IS NULL;
                          """;

        return Convert.ToInt32(cmd.ExecuteScalar());
    }

    public List<string> GetGameUsage()
    {
        List<string> gameUsage = new List<string>();

        using var conn = new SqliteConnection(_connectionString);
        conn.Open();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
                          SELECT g.name, COUNT(gd.id) AS play_count
                          FROM games g
                          LEFT JOIN game_data gd ON g.id = gd.game_id
                          GROUP BY g.id, g.name
                          ORDER BY play_count DESC, g.name ASC;
                          """;

        using var reader = cmd.ExecuteReader();

        while (reader.Read())
        {
            string gameName = reader.GetString(0);
            int playCount = reader.GetInt32(1);

            gameUsage.Add($"{gameName} - {playCount} play(s)");
        }

        return gameUsage;
    }

    public List<string> GetRecentSessions()
    {
        List<string> recentSessions = new List<string>();

        using var conn = new SqliteConnection(_connectionString);
        conn.Open();

        using var cmd = conn.CreateCommand();
        // Name comes from visitors (LEFT JOIN, so plays with no name still show); adult flag comes from sessions
        cmd.CommandText = """
                          SELECT COALESCE(v.name, 'Anonymous') AS player,
                                 s.is_adult,
                                 g.name,
                                 gd.time_played
                          FROM game_data gd
                          JOIN sessions s ON gd.session_id = s.id
                          LEFT JOIN visitors v ON v.session_id = gd.session_id
                          JOIN games g ON gd.game_id = g.id
                          ORDER BY gd.started_at DESC
                          LIMIT 10;
                          """;

        using var reader = cmd.ExecuteReader();

        while (reader.Read())
        {
            string username = reader.GetString(0);
            string gameName = reader.GetString(2);
            int timePlayed = reader.GetInt32(3);

            // is_adult is NULL when the survey was skipped
            string ageGroup = reader.IsDBNull(1) ? "Not given"
                            : reader.GetInt32(1) == 1 ? "Adult"
                            : "Under 18";
            int minutes = timePlayed / 60;
            int seconds = timePlayed % 60;

            recentSessions.Add($"{username} | {ageGroup} | {gameName} | {minutes}m {seconds}s");
        }

        return recentSessions;
    }

    public List<LeaderboardEntry> GetLeaderboard(int gameId, int limit = 5)
    {
        List<LeaderboardEntry> leaderboard = new List<LeaderboardEntry>();

        using var conn = new SqliteConnection(_connectionString);
        conn.Open();

        // Public leaderboard: hidden entries stay in game_data for analytics but are not shown here.
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
                          SELECT d.id,
                                 COALESCE(v.name, 'Anonymous') AS player,
                                 d.score
                          FROM game_data d
                          LEFT JOIN visitors v ON v.session_id = d.session_id
                          WHERE d.game_id = $gameId
                            AND d.leaderboard_hidden = 0
                          ORDER BY d.score IS NULL, d.score DESC, d.started_at DESC
                          LIMIT $limit;
                          """;
        cmd.Parameters.AddWithValue("$gameId", gameId);
        cmd.Parameters.AddWithValue("$limit", limit);

        using var reader = cmd.ExecuteReader();

        while (reader.Read())
        {
            leaderboard.Add(new LeaderboardEntry
            {
                GameDataId = reader.GetInt32(0),
                Rank = leaderboard.Count + 1,
                Username = reader.GetString(1),
                Score = reader.IsDBNull(2) ? null : reader.GetInt32(2),
                IsHidden = false
            });
        }

        return leaderboard;
    }

    public List<LeaderboardEntry> GetLeaderboardForManagement(int gameId, int limit = 100)
    {
        List<LeaderboardEntry> entries = new List<LeaderboardEntry>();

        using var conn = new SqliteConnection(_connectionString);
        conn.Open();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
                          SELECT d.id,
                                 COALESCE(v.name, 'Anonymous') AS player,
                                 d.score,
                                 d.leaderboard_hidden
                          FROM game_data d
                          LEFT JOIN visitors v ON v.session_id = d.session_id
                          WHERE d.game_id = $gameId
                          ORDER BY d.score IS NULL, d.score DESC, d.started_at DESC
                          LIMIT $limit;
                          """;
        cmd.Parameters.AddWithValue("$gameId", gameId);
        cmd.Parameters.AddWithValue("$limit", limit);

        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            entries.Add(new LeaderboardEntry
            {
                GameDataId = reader.GetInt32(0),
                Username = reader.GetString(1),
                Score = reader.IsDBNull(2) ? null : reader.GetInt32(2),
                IsHidden = reader.GetInt32(3) == 1
            });
        }

        return entries;
    }

    public void SetLeaderboardEntryHidden(int gameDataId, bool hidden)
    {
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
                          UPDATE game_data
                          SET leaderboard_hidden = $hidden
                          WHERE id = $id;
                          """;
        cmd.Parameters.AddWithValue("$hidden", hidden ? 1 : 0);
        cmd.Parameters.AddWithValue("$id", gameDataId);

        cmd.ExecuteNonQuery();
    }

    //records one problem with a game. errorType should be one of the GameErrorType constants.
    public void LogGameError(int gameId, string errorType, string? details)
    {
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();
 
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
                          INSERT INTO game_errors (game_id, error_type, details, occurred_at)
                          VALUES ($gameId, $errorType, $details, $occurredAt);
                          """;
        cmd.Parameters.AddWithValue("$gameId", gameId);
        cmd.Parameters.AddWithValue("$errorType", errorType);
        cmd.Parameters.AddWithValue("$details", (object?)details ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$occurredAt", ToDbTime(DateTime.UtcNow));
 
        cmd.ExecuteNonQuery();
    }

    
    //per game: how many errors since sinceUtc, and when the most recent error ever was.
    //games with no errors at all are not in the result.
    public Dictionary<int, GameErrorSummary> GetErrorSummary(DateTime sinceUtc)
    {
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();
 
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
                          SELECT game_id,
                                 SUM(CASE WHEN occurred_at >= $since THEN 1 ELSE 0 END) AS recent_errors,
                                 MAX(occurred_at) AS last_error
                          FROM game_errors
                          GROUP BY game_id;
                          """;
        cmd.Parameters.AddWithValue("$since", ToDbTime(sinceUtc));
 
        var results = new Dictionary<int, GameErrorSummary>();
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            int gameId = reader.GetInt32(0);
            int recentErrors = reader.GetInt32(1);
            DateTime lastError = DateTime.Parse(reader.GetString(2), null, DateTimeStyles.RoundtripKind);
 
            results[gameId] = new GameErrorSummary(recentErrors, lastError);
        }
        return results;
    }

    
    //creates the anonymous record, returns the new session id.
    //isAdult goes null if skipped.
    public int CreateSession(DateTime startedAtUtc, bool? isAdult)
    {
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();
 
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
                          INSERT INTO sessions (started_at, is_adult)
                          VALUES ($startedAt, $isAdult)
                          RETURNING id;
                          """;
        cmd.Parameters.AddWithValue("$startedAt", ToDbTime(startedAtUtc));
        // C# null isn't accepted as a parameter value; DBNull.Value means SQL NULL
        cmd.Parameters.AddWithValue("$isAdult", isAdult is null ? DBNull.Value : (object)(isAdult.Value ? 1 : 0));
 
        return Convert.ToInt32(cmd.ExecuteScalar());
    }
    
    //saves the name from the survey, linked to its session. 
    public void InsertVisitor(int sessionId, string name)
    {
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();
 
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
                          INSERT INTO visitors (session_id, name, created_at)
                          VALUES ($sessionId, $name, $createdAt);
                          """;
        cmd.Parameters.AddWithValue("$sessionId", sessionId);
        cmd.Parameters.AddWithValue("$name", name);
        cmd.Parameters.AddWithValue("$createdAt", ToDbTime(DateTime.UtcNow));
 
        cmd.ExecuteNonQuery();
    }



    public DashboardSummary GetDashboardSummary(DateTime startDate, DateTime endDate)
    {
        string startUtc = ToDbTime(startDate);
        string endUtc = ToDbTime(endDate);

        using var conn = new SqliteConnection(_connectionString);
        conn.Open();

        using var summaryCmd = conn.CreateCommand();
        summaryCmd.CommandText = """
            SELECT COUNT(*),
                COALESCE(AVG(d.time_played), 0),
                COALESCE(SUM(CASE WHEN d.outcome = 'completed' THEN 1 ELSE 0 END), 0),
                COUNT(CASE WHEN s.is_adult = 1 THEN 1 END),
                COUNT(CASE WHEN s.is_adult = 0 THEN 1 END),
                COUNT(CASE WHEN s.is_adult IS NULL THEN 1 END)
            FROM game_data d
            LEFT JOIN sessions s ON s.id = d.session_id
            WHERE d.started_at >= $startUtc
                AND d.started_at < $endUtc;
            """;
        summaryCmd.Parameters.AddWithValue("$startUtc", startUtc);
        summaryCmd.Parameters.AddWithValue("$endUtc", endUtc);

        int totalSessions;
        double averagePlaytime;
        int completedSessions;
        int adultSessions;
        int nonAdultSessions;
        int unreportedSessions;

        using (var reader = summaryCmd.ExecuteReader())
        {
            reader.Read();
            totalSessions = reader.GetInt32(0);
            averagePlaytime = reader.GetDouble(1);
            completedSessions = reader.GetInt32(2);
            adultSessions = reader.GetInt32(3);
            nonAdultSessions = reader.GetInt32(4);
            unreportedSessions = reader.GetInt32(5);
        }

        using var popularCmd = conn.CreateCommand();
        popularCmd.CommandText = """
            SELECT g.name
            FROM game_data d
            JOIN games g ON g.id = d.game_id
            WHERE d.started_at >= $startUtc
              AND d.started_at < $endUtc
            GROUP BY g.name COLLATE NOCASE
            ORDER BY COUNT(d.id) DESC, g.name ASC
            LIMIT 1;
            """;
        popularCmd.Parameters.AddWithValue("$startUtc", startUtc);
        popularCmd.Parameters.AddWithValue("$endUtc", endUtc);

        string mostPopularGame = popularCmd.ExecuteScalar() as string ?? "No sessions";

        return new DashboardSummary
        {
            TotalSessions = totalSessions,
            MostPopularGame = mostPopularGame,
            AveragePlaytimeSeconds = averagePlaytime,
            CompletionRate = totalSessions == 0
        ? 0
        : completedSessions / (double)totalSessions,
            AdultSessions = adultSessions,
            NonAdultSessions = nonAdultSessions,
            UnreportedSessions = unreportedSessions
        };
    }

    public List<ActivityPoint> GetActivityData(string period, DateTime referenceDate)
    {
        DateTime startDate;
        DateTime endDate;
        var points = new List<ActivityPoint>();

        if (period == "Day")
        {
            startDate = referenceDate.Date;
            endDate = startDate.AddDays(1);

            for (int hour = 0; hour < 24; hour++)
            {
                points.Add(new ActivityPoint
                {
                    Label = new DateTime(2000, 1, 1, hour, 0, 0).ToString("h tt"),
                    SessionCount = 0
                });
            }
        }
        else if (period == "Week")
        {
            int dayOffset = ((int)referenceDate.DayOfWeek + 6) % 7;
            startDate = referenceDate.Date.AddDays(-dayOffset);
            endDate = startDate.AddDays(7);

            for (int day = 0; day < 7; day++)
            {
                points.Add(new ActivityPoint
                {
                    Label = startDate.AddDays(day).ToString("ddd"),
                    SessionCount = 0
                });
            }
        }
        else if (period == "Quarter")
        {
            int quarterStartMonth = ((referenceDate.Month - 1) / 3) * 3 + 1;
            startDate = new DateTime(referenceDate.Year, quarterStartMonth, 1);
            endDate = startDate.AddMonths(3);
            int weekCount = (int)Math.Ceiling((endDate - startDate).TotalDays / 7.0);

            for (int week = 0; week < weekCount; week++)
            {
                points.Add(new ActivityPoint
                {
                    Label = $"W{week + 1}",
                    SessionCount = 0
                });
            }
        }
        else if (period == "Year")
        {
            startDate = new DateTime(referenceDate.Year, 1, 1);
            endDate = startDate.AddYears(1);

            for (int month = 1; month <= 12; month++)
            {
                points.Add(new ActivityPoint
                {
                    Label = new DateTime(referenceDate.Year, month, 1).ToString("MMM"),
                    SessionCount = 0
                });
            }
        }
        else
        {
            startDate = new DateTime(referenceDate.Year, referenceDate.Month, 1);
            endDate = startDate.AddMonths(1);
            int daysInMonth = DateTime.DaysInMonth(referenceDate.Year, referenceDate.Month);

            for (int day = 1; day <= daysInMonth; day++)
            {
                points.Add(new ActivityPoint
                {
                    Label = day.ToString(),
                    SessionCount = 0
                });
            }
        }

        using var conn = new SqliteConnection(_connectionString);
        conn.Open();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT started_at
            FROM game_data
            WHERE started_at >= $startUtc
              AND started_at < $endUtc;
            """;
        cmd.Parameters.AddWithValue("$startUtc", ToDbTime(startDate));
        cmd.Parameters.AddWithValue("$endUtc", ToDbTime(endDate));

        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            DateTime localTime = DateTime.Parse(
                reader.GetString(0),
                null,
                DateTimeStyles.RoundtripKind).ToLocalTime();

            int index;

            if (period == "Day")
            {
                index = localTime.Hour;
            }
            else if (period == "Week")
            {
                index = (localTime.Date - startDate.Date).Days;
            }
            else if (period == "Quarter")
            {
                index = (int)((localTime.Date - startDate.Date).TotalDays / 7);
            }
            else if (period == "Year")
            {
                index = localTime.Month - 1;
            }
            else
            {
                index = localTime.Day - 1;
            }

            if (index >= 0 && index < points.Count)
            {
                points[index].SessionCount++;
            }
        }

        SetActivityBarHeights(points);
        return points;
    }

    public List<GamePopularityItem> GetGamePopularity(DateTime startDate, DateTime endDate)
    {
        var items = new List<GamePopularityItem>();

        using var conn = new SqliteConnection(_connectionString);
        conn.Open();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT MIN(g.id) AS canonical_id,
                   g.name,
                   MAX(g.is_enabled) AS is_enabled,
                   COUNT(d.id) AS session_count
            FROM games g
            LEFT JOIN game_data d
              ON d.game_id = g.id
             AND d.started_at >= $startUtc
             AND d.started_at < $endUtc
            GROUP BY g.name COLLATE NOCASE
            ORDER BY session_count DESC, g.name ASC;
            """;
        cmd.Parameters.AddWithValue("$startUtc", ToDbTime(startDate));
        cmd.Parameters.AddWithValue("$endUtc", ToDbTime(endDate));

        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            items.Add(new GamePopularityItem
            {
                GameId = reader.GetInt32(0),
                GameName = reader.GetString(1),
                IsEnabled = reader.GetInt32(2) == 1,
                SessionCount = reader.GetInt32(3)
            });
        }

        SetPopularityBarWidths(items);
        return items;
    }

    public List<CategoryUsageItem> GetCategoryUsage(DateTime startDate, DateTime endDate)
    {
        string[] categoryNames =
        {
            "Corps Mission",
            "Cultural/Historical",
            "Environmental",
            "General Safety",
            "Project Tour",
            "Water Safety"
        };

        var items = new Dictionary<string, CategoryUsageItem>(StringComparer.OrdinalIgnoreCase);
        foreach (string category in categoryNames)
        {
            items[category] = new CategoryUsageItem
            {
                CategoryName = category,
                SessionCount = 0
            };
        }

        using var conn = new SqliteConnection(_connectionString);
        conn.Open();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT g.educational_category,
                   g.name,
                   COUNT(d.id) AS session_count
            FROM games g
            LEFT JOIN game_data d
              ON d.game_id = g.id
             AND d.started_at >= $startUtc
             AND d.started_at < $endUtc
            WHERE g.educational_category IS NOT NULL
            GROUP BY g.educational_category, g.name COLLATE NOCASE
            ORDER BY g.educational_category, session_count DESC, g.name ASC;
            """;
        cmd.Parameters.AddWithValue("$startUtc", ToDbTime(startDate));
        cmd.Parameters.AddWithValue("$endUtc", ToDbTime(endDate));

        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            string category = reader.GetString(0);
            if (!items.TryGetValue(category, out CategoryUsageItem? item))
            {
                continue;
            }

            string gameName = reader.GetString(1);
            int sessionCount = reader.GetInt32(2);

            item.SessionCount += sessionCount;
            item.Games.Add($"{gameName} ({sessionCount} sessions)");
        }

        var result = new List<CategoryUsageItem>();
        foreach (string category in categoryNames)
        {
            result.Add(items[category]);
        }

        SetCategoryBarWidths(result);
        return result;
    }

    public GameDetailSummary GetGameDetails(
        int gameId,
        string gameName,
        DateTime startDate,
        DateTime endDate)
    {
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT COUNT(*),
                   COALESCE(AVG(time_played), 0),
                   COALESCE(SUM(CASE WHEN outcome = 'completed' THEN 1 ELSE 0 END), 0),
                   COALESCE(SUM(CASE WHEN outcome = 'early_exit' THEN 1 ELSE 0 END), 0),
                   COALESCE(SUM(CASE WHEN outcome = 'timeout' THEN 1 ELSE 0 END), 0),
                   COALESCE(SUM(CASE WHEN outcome = 'crash' THEN 1 ELSE 0 END), 0),
                   COALESCE(SUM(CASE WHEN outcome = 'unknown' THEN 1 ELSE 0 END), 0),
                   MAX(score)
            FROM game_data d
            JOIN games g ON g.id = d.game_id
            WHERE g.name = $gameName COLLATE NOCASE
              AND d.started_at >= $startUtc
              AND d.started_at < $endUtc;
            """;
        cmd.Parameters.AddWithValue("$gameName", gameName);
        cmd.Parameters.AddWithValue("$startUtc", ToDbTime(startDate));
        cmd.Parameters.AddWithValue("$endUtc", ToDbTime(endDate));

        int totalSessions;
        double averagePlaytime;
        int completed;
        int abandoned;
        int timeout;
        int crashed;
        int unknown;
        int? bestScore;

        using (var reader = cmd.ExecuteReader())
        {
            reader.Read();
            totalSessions = reader.GetInt32(0);
            averagePlaytime = reader.GetDouble(1);
            completed = reader.GetInt32(2);
            abandoned = reader.GetInt32(3);
            timeout = reader.GetInt32(4);
            crashed = reader.GetInt32(5);
            unknown = reader.GetInt32(6);
            bestScore = reader.IsDBNull(7) ? null : reader.GetInt32(7);
        }

        using var errorCmd = conn.CreateCommand();
        errorCmd.CommandText = """
            SELECT COUNT(*)
            FROM game_errors e
            JOIN games g ON g.id = e.game_id
            WHERE g.name = $gameName COLLATE NOCASE
              AND e.occurred_at >= $startUtc
              AND e.occurred_at < $endUtc;
            """;
        errorCmd.Parameters.AddWithValue("$gameName", gameName);
        errorCmd.Parameters.AddWithValue("$startUtc", ToDbTime(startDate));
        errorCmd.Parameters.AddWithValue("$endUtc", ToDbTime(endDate));
        int technicalIssues = Convert.ToInt32(errorCmd.ExecuteScalar());

        return new GameDetailSummary
        {
            GameId = gameId,
            GameName = gameName,
            TotalSessions = totalSessions,
            AveragePlaytimeSeconds = averagePlaytime,
            CompletionRate = totalSessions == 0
                ? 0
                : completed / (double)totalSessions,
            BestScore = bestScore,
            Completed = completed,
            Abandoned = abandoned,
            Timeout = timeout,
            TechnicalIssues = technicalIssues,
            Crashed = crashed,
            Unknown = unknown,
            OtherExits = crashed + unknown
        };
    }

    private static void SetActivityBarHeights(List<ActivityPoint> points)
    {
        int maxSessions = Math.Max(1, points.Count == 0 ? 0 : points.Max(point => point.SessionCount));

        foreach (ActivityPoint point in points)
        {
            point.BarHeight = point.SessionCount == 0
                ? 0
            : Math.Max(8, point.SessionCount / (double)maxSessions * 245);
        }
    }

    private static void SetPopularityBarWidths(List<GamePopularityItem> items)
    {
        int maxSessions = Math.Max(1, items.Count == 0 ? 0 : items.Max(item => item.SessionCount));

        foreach (GamePopularityItem item in items)
        {
            item.BarWidth = item.SessionCount == 0
                ? 4
                : Math.Max(12, item.SessionCount / (double)maxSessions * 500);
        }
    }

    private static void SetCategoryBarWidths(List<CategoryUsageItem> items)
    {
        int maxSessions = Math.Max(1, items.Count == 0 ? 0 : items.Max(item => item.SessionCount));

        foreach (CategoryUsageItem item in items)
        {
            item.BarWidth = item.SessionCount == 0
                ? 4
                : Math.Max(12, item.SessionCount / (double)maxSessions * 500);
        }
    }

}
