using UnityEngine;

// TEMPORARY test helper: press T while playing to send a fake score to the kiosk.
// Delete this file before building the game for the kiosk.
public class LeaderboardTestKey : MonoBehaviour
{
    private int testScore;

    // Creates itself when Play starts, so no scene setup is needed
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Create()
    {
        if (!Application.isEditor)
            return;

        var go = new GameObject("LeaderboardTestKey");
        DontDestroyOnLoad(go);
        go.AddComponent<LeaderboardTestKey>();
        Debug.Log("Leaderboard test ready: press T in the Game view to send a test score.");
    }

    private void Update()
    {
        if (Input.GetKeyDown(KeyCode.T))
        {
            testScore += 100;
            LeaderboardBridge.ReportScore(testScore);
        }
    }
}
