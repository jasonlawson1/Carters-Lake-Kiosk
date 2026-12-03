using System;
using System.IO;
using System.Text.Json;

namespace Capstone_UI.Services;

public record GameResult(string? Outcome, int? Score, bool IsConfirmed);

public static class GameResultReader
{
    public static readonly string DefaultResultFile = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "KSUGameLauncher",
        "game_result.json");

    public static GameResult Read(DateTimeOffset launchedAt, string? resultFile = null)
    {
        resultFile ??= DefaultResultFile;

        // Preferred contract for all games.
        GameResult result = TryReadResultFile(resultFile, launchedAt);
        if (result.IsConfirmed)
            return result;

        // Backward-compatible path: scoring games may add "outcome"
        // to the existing live_score.json file.
        string scoreFile = LiveScoreReader.DefaultScoreFile;
        GameResult liveScoreResult = TryReadResultFile(scoreFile, launchedAt);

        int? score = liveScoreResult.Score ?? LiveScoreReader.TryReadScore(launchedAt);

        return new GameResult(
            liveScoreResult.Outcome,
            score,
            liveScoreResult.IsConfirmed);
    }

    private static GameResult TryReadResultFile(
        string path,
        DateTimeOffset launchedAt)
    {
        try
        {
            if (!File.Exists(path))
                return new GameResult(null, null, false);

            DateTimeOffset writtenAt = File.GetLastWriteTimeUtc(path);
            if (writtenAt < launchedAt)
                return new GameResult(null, null, false);

            using var doc = JsonDocument.Parse(File.ReadAllText(path));
            JsonElement root = doc.RootElement;

            string? outcome = null;
            int? score = null;

            if (root.TryGetProperty("outcome", out JsonElement outcomeElement) &&
                outcomeElement.ValueKind == JsonValueKind.String)
            {
                string? raw = outcomeElement.GetString();

                if (raw == PlayOutcome.Completed ||
                    raw == PlayOutcome.EarlyExit ||
                    raw == PlayOutcome.Timeout)
                {
                    outcome = raw;
                }
            }

            if (root.TryGetProperty("score", out JsonElement scoreElement))
            {
                if (scoreElement.ValueKind == JsonValueKind.Number &&
                    scoreElement.TryGetInt32(out int number))
                {
                    score = number;
                }
                else if (scoreElement.ValueKind == JsonValueKind.String &&
                         int.TryParse(scoreElement.GetString(), out int fromText))
                {
                    score = fromText;
                }
            }

            return new GameResult(
                outcome,
                score,
                outcome != null);
        }
        catch
        {
            return new GameResult(null, null, false);
        }
    }
}
