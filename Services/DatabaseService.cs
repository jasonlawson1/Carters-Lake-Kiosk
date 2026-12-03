using System;
using System.IO;
using System.Windows.Media;
using Microsoft.Data.Sqlite;
using System.Collections.Generic;
using Capstone_UI.Models;
using System.Globalization;

namespace Capstone_UI.Services;

public record GameErrorSummary(int RecentErrors, DateTime LastErrorUtc);

public static class PlayOutcome
{
    public const string Completed = "completed";
    public const string EarlyExit = "early_exit";
    public const string Timeout   = "timeout";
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
                outcome      TEXT    NOT NULL CHECK (outcome IN ('completed', 'early_exit', 'timeout')),
                score        INTEGER,                                  -- NULL if the game has no scoreboard
                started_at   TEXT    NOT NULL,                         -- UTC
                ended_at     TEXT    NOT NULL,                         -- UTC
                time_played  INTEGER NOT NULL                          -- seconds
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
                          INSERT OR IGNORE INTO games (id, name, is_enabled, educational_category)
                          VALUES ($id, $name, 1, $category);
                          """;
        cmd.Parameters.AddWithValue("$id", id);
        cmd.Parameters.AddWithValue("$name", name);
        cmd.Parameters.AddWithValue("$category", (object?)category ?? DBNull.Value);
 
        cmd.ExecuteNonQuery();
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

        // Highest score first (plays without a score sort last); ties fall back to most recent play
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
                          SELECT COALESCE(v.name, 'Anonymous') AS player,
                                d.score,
                                d.time_played,
                                d.started_at
                                FROM game_data d
                                LEFT JOIN visitors v ON v.session_id = d.session_id
                                WHERE d.game_id = $gameId
                                ORDER BY d.score DESC, d.started_at DESC
                                LIMIT $limit;
                          """;
        // These names must match the $names in the SQL exactly
        cmd.Parameters.AddWithValue("$gameId", gameId);
        cmd.Parameters.AddWithValue("$limit", limit);

        using var reader = cmd.ExecuteReader();

        while (reader.Read())
        {
            leaderboard.Add(new LeaderboardEntry
            {
                Rank = leaderboard.Count + 1,
                Username = reader.GetString(0),
                Score = reader.IsDBNull(1) ? null : reader.GetInt32(1)
            });
        }

        return leaderboard;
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


}