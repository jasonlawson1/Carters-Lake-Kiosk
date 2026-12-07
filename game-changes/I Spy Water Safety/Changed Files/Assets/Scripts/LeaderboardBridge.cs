using System;
using System.IO;
using UnityEngine;

// Carter's Lake Kiosk leaderboard bridge.
//
// SETUP (2 steps):
//   1. Save this file as LeaderboardBridge.cs anywhere in your Assets folder.
//   2. Change GameId below to your game's name.
//
// Then, wherever your game changes the player's score, add this one line:
//   LeaderboardBridge.ReportScore(yourScore);
//
// No GameObject or Inspector setup is needed.
public static class LeaderboardBridge
{
    // ===== CHANGE THIS LINE to your game's name (letters, numbers, dashes) =====
    private const string GameId = "I Spy Water Saftey";

    // ===== Do not change anything below this line =====

    [Serializable]
    private class LiveScore
    {
        public string gameId;
        public string player;
        public int score;
        public string updatedAt;
    }

    // The kiosk reads the score from %LOCALAPPDATA%\KSUGameLauncher\live_score.json after the game closes
    private static readonly string ScoreFilePath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "KSUGameLauncher",
        "live_score.json");

    // Call this every time the score changes. The last score written before the game closes is the one saved.
    public static void ReportScore(int newScore)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(ScoreFilePath));

            LiveScore data = new LiveScore
            {
                gameId = GameId,
                player = "", // The kiosk asks for the player's name after the game closes
                score = newScore,
                updatedAt = DateTime.UtcNow.ToString("O")
            };

            File.WriteAllText(ScoreFilePath, JsonUtility.ToJson(data, true));

            Debug.Log("Launcher score exported: " + newScore);
        }
        catch (Exception e) // Never let the leaderboard crash the game
        {
            Debug.LogWarning("LeaderboardBridge could not write the score file: " + e.Message);
        }
    }
}
