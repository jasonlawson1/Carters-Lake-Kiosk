using Microsoft.Data.Sqlite;
using System;
using System.Collections.Generic;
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

    public List<GameplayCsvRow> GetGameplayCsvRows(
        DateTime startDate,
        DateTime endDateExclusive)
    {
        var rows = new List<GameplayCsvRow>();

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

        using var reader = cmd.ExecuteReader();

        while (reader.Read())
        {
            rows.Add(new GameplayCsvRow
            {
                SessionId = reader.GetInt32(0),
                Game = reader.GetString(1),
                EducationalCategory = reader.GetString(2),
                StartedAt = reader.GetString(3),
                EndedAt = reader.GetString(4),
                DurationSeconds = reader.GetInt32(5),
                Outcome = reader.GetString(6),
                Score = reader.IsDBNull(7)
                    ? null
                    : reader.GetInt32(7),
                AgeGroup = reader.GetString(8)
            });
        }

        return rows;
    }

    public int ExportGameplayCsv(
        IEnumerable<GameplayCsvRow> rows,
        string destinationPath)
    {
        static string Csv(string value)
        {
            string escaped = value.Replace("\"", "\"\"");
            return "\"" + escaped + "\"";
        }

        int rowCount = 0;

        using var writer = new StreamWriter(
            destinationPath,
            false,
            new UTF8Encoding(
                encoderShouldEmitUTF8Identifier: true));

        writer.WriteLine(
            "Session ID,Game,Educational Category,Started At,Ended At,Duration Seconds,Outcome,Score,Age Group");

        foreach (GameplayCsvRow row in rows)
        {
            writer.WriteLine(string.Join(",",
                row.SessionId.ToString(CultureInfo.InvariantCulture),
                Csv(row.Game),
                Csv(row.EducationalCategory),
                Csv(row.StartedAt),
                Csv(row.EndedAt),
                row.DurationSeconds.ToString(CultureInfo.InvariantCulture),
                Csv(row.Outcome),
                row.Score?.ToString(CultureInfo.InvariantCulture) ?? "",
                Csv(row.AgeGroup)));

            rowCount++;
        }

        return rowCount;
    }

    public int ExportGameplayCsv(
        DateTime startDate,
        DateTime endDateExclusive,
        string destinationPath)
    {
        List<GameplayCsvRow> rows =
            GetGameplayCsvRows(
                startDate,
                endDateExclusive);

        return ExportGameplayCsv(
            rows,
            destinationPath);
    }
}

public class GameplayCsvRow
{
    public int SessionId { get; set; }
    public string Game { get; set; } = "";
    public string EducationalCategory { get; set; } = "";
    public string StartedAt { get; set; } = "";
    public string EndedAt { get; set; } = "";
    public int DurationSeconds { get; set; }
    public string Outcome { get; set; } = "";
    public int? Score { get; set; }
    public string AgeGroup { get; set; } = "";
}
