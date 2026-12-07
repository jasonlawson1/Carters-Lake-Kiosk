using System;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;

public class LeaderboardBridge : MonoBehaviour
{
    [Serializable]
    private class LiveScore
    {
        public string gameId;
        public string player;
        public int score;
        public string updatedAt;
    }

    [SerializeField]
    private string gameId = "boating";

    [SerializeField]
    private string playerName = "Demo Player";

    private string scoreFilePath;
    private ScoreController scoreController;

    private void Awake()
    {
        string folder = Path.Combine(
            Environment.GetFolderPath(
                Environment.SpecialFolder.LocalApplicationData),
            "KSUGameLauncher"
        );

        Directory.CreateDirectory(folder);

        scoreFilePath = Path.Combine(
            folder,
            "live_score.json"
        );
    }

    private void Start()
    {
        scoreController = FindObjectOfType<ScoreController>();

        if (scoreController == null)
        {
            Debug.LogWarning("LeaderboardBridge could not find ScoreController.");
        }
    }

    private void Update()
    {
        if (Keyboard.current != null &&
            Keyboard.current.spaceKey.wasPressedThisFrame)
        {
            if (scoreController == null)
            {
                scoreController = FindObjectOfType<ScoreController>();
            }

            if (scoreController != null)
            {
                scoreController.ApplyCustomReward(100);
                Debug.Log("Test score +100");
            }
        }
    }

    private void OnEnable()
    {
        ScoreController.onScoreChanged += HandleScoreChanged;
    }

    private void OnDisable()
    {
        ScoreController.onScoreChanged -= HandleScoreChanged;
    }

    private void HandleScoreChanged(int newScore)
    {
        LiveScore data = new LiveScore
        {
            gameId = gameId,
            player = playerName,
            score = newScore,
            updatedAt = DateTime.Now.ToString("O")
        };

        string json = JsonUtility.ToJson(data, true);

        File.WriteAllText(scoreFilePath, json);

        Debug.Log("Launcher score exported: " + newScore);
    }
}