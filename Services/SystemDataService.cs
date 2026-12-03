using Microsoft.Data.Sqlite;
using System;
using System.Globalization;
using System.IO;
using System.Text;

namespace Capstone_UI.Services;

public class SystemDataService
{
    private readonly string _connectionString;

    public SystemDataService(string? dbPath = null)
    {
        if (dbPath == null)
        {
            string folder = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "CapstoneUI");

            Directory.CreateDirectory(folder);
            dbPath = Path.Combine(folder, "gamehub.db");
        }

        _connectionString = $"Data Source={dbPath};Foreign Keys=True";
    }

    private static string ToDbTime(DateTime value) =>
        value.ToUniversalTime().ToString("O");

    public int DeleteAllPersonalData()
    {
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();

        using var cmd = conn.CreateCommand();

        // Only identifying visitor records are removed.
        // sessions and game_data remain intact, so scores and analytics remain.
        cmd.CommandText = "DELETE FROM visitors;";

        return cmd.ExecuteNonQuery();
    }

    public int DeleteExpiredPersonalData(DateTime cutoffUtc)
    {
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
                          DELETE FROM visitors
                          WHERE created_at < $cutoffUtc;
                          """;

        cmd.Parameters.AddWithValue(
            "$cutoffUtc",
            ToDbTime(cutoffUtc));

        return cmd.ExecuteNonQuery();
    }

    public int ExportGameplayCsv(
        DateTime startDate,
        DateTime endDateExclusive,
        string destinationPath)
    {
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
                          SELECT d.session_id,
                                 g.name,
                                 COALESCE(g.educational_category, ''),
                                 d.started_at,
                                 d.ended_at,
                                 d.time_played,
                                 d.outcome,
                                 d.score,
                                 CASE
                                     WHEN s.is_adult = 1 THEN 'Adult'
                                     WHEN s.is_adult = 0 THEN 'Under 18'
                                     ELSE 'Skipped'
                                 END AS age_group
                          FROM game_data d
                          JOIN games g ON g.id = d.game_id
                          JOIN sessions s ON s.id = d.session_id
                          WHERE d.started_at >= $startUtc
                            AND d.started_at < $endUtc
                          ORDER BY d.started_at ASC;
                          """;

        cmd.Parameters.AddWithValue(
            "$startUtc",
            ToDbTime(startDate));

        cmd.Parameters.AddWithValue(
            "$endUtc",
            ToDbTime(endDateExclusive));

        static string Csv(string value)
        {
            string escaped = value.Replace("\"", "\"\"");
            return $"\"{escaped}\"";
        }

        int rowCount = 0;

        using var writer = new StreamWriter(
            destinationPath,
            false,
            new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));

        writer.WriteLine(
            "Session ID,Game,Educational Category,Started At,Ended At,Duration Seconds,Outcome,Score,Age Group");

        using var reader = cmd.ExecuteReader();

        while (reader.Read())
        {
            string sessionId =
                reader.GetInt32(0).ToString(CultureInfo.InvariantCulture);

            string game = reader.GetString(1);
            string category = reader.GetString(2);
            string startedAt = reader.GetString(3);
            string endedAt = reader.GetString(4);

            string duration =
                reader.GetInt32(5).ToString(CultureInfo.InvariantCulture);

            string outcome = reader.GetString(6);

            string score = reader.IsDBNull(7)
                ? ""
                : reader.GetInt32(7)
                    .ToString(CultureInfo.InvariantCulture);

            string ageGroup = reader.GetString(8);

            writer.WriteLine(string.Join(",",
                sessionId,
                Csv(game),
                Csv(category),
                Csv(startedAt),
                Csv(endedAt),
                duration,
                Csv(outcome),
                score,
                Csv(ageGroup)));

            rowCount++;
        }

        return rowCount;
    }
}
