using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// One-time setup tools (safe to run more than once):
//   Tools > Add Exit Buttons Under Restart  - an "Exit" button under every Restart button
//   Tools > Add Quit Button To Main Menu    - a "Quit" button under Settings on the main menu
// Both close the game through ExitGameButton.ExitGame(), which returns the player to the kiosk.
public static class AddExitButtons
{
    private static readonly string[] GameplayScenePaths =
    {
        "Assets/Scenes/SelectCharacter.unity",
        "Assets/Scenes/CameraMovement.unity"
    };

    private const string MainMenuScenePath = "Assets/Scenes/MainMenu.unity";
    private const string MainMenuButtonPath = "Canvas/MainMenu/Settings";

    private const float Gap = 10f;            // Space between the Restart and Exit buttons
    private const float MainMenuSpacing = 168f; // Matches the spacing between the existing main menu buttons

    [MenuItem("Tools/Add Exit Buttons Under Restart")]
    private static void AddExitButtonsUnderRestart()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return;

        string startingScene = SceneManager.GetActiveScene().path;
        int added = 0;

        foreach (string path in GameplayScenePaths)
        {
            Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);

            // Collect first, since adding buttons while looping would change the list
            var restartButtons = new List<Button>();
            foreach (GameObject root in scene.GetRootGameObjects())
                foreach (Button button in root.GetComponentsInChildren<Button>(true))
                    if (IsRestartButton(button))
                        restartButtons.Add(button);

            foreach (Button restart in restartButtons)
            {
                float offset = ((RectTransform)restart.transform).sizeDelta.y + Gap;
                if (AddCloseButtonBelow(restart, "ExitButton", "Exit", offset))
                    added++;
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        ReopenScene(startingScene);
        Debug.Log("Add Exit Buttons: added " + added + " Exit button(s).");
    }

    [MenuItem("Tools/Add Quit Button To Main Menu")]
    private static void AddQuitButtonToMainMenu()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return;

        string startingScene = SceneManager.GetActiveScene().path;
        Scene scene = EditorSceneManager.OpenScene(MainMenuScenePath, OpenSceneMode.Single);

        GameObject settings = GameObject.Find(MainMenuButtonPath);
        if (settings == null)
        {
            Debug.LogError("Add Quit Button: could not find " + MainMenuButtonPath + " in " + MainMenuScenePath);
            return;
        }

        bool added = AddCloseButtonBelow(settings.GetComponent<Button>(), "QuitButton", "Quit", MainMenuSpacing);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        ReopenScene(startingScene);

        Debug.Log(added ? "Add Quit Button: added Quit button to the main menu." : "Add Quit Button: main menu already has a Quit button.");
    }

    private static bool IsRestartButton(Button button)
    {
        for (int i = 0; i < button.onClick.GetPersistentEventCount(); i++)
            if (button.onClick.GetPersistentMethodName(i) == "Restart")
                return true;
        return false;
    }

    // Copies a button, moves the copy down by offset, and makes it close the game
    private static bool AddCloseButtonBelow(Button source, string newName, string label, float offset)
    {
        Transform parent = source.transform.parent;
        if (parent.Find(newName) != null)
            return false; // Already added on an earlier run

        GameObject copy = Object.Instantiate(source.gameObject, parent);
        copy.name = newName;
        copy.transform.SetSiblingIndex(source.transform.GetSiblingIndex() + 1);

        var sourceRect = (RectTransform)source.transform;
        ((RectTransform)copy.transform).anchoredPosition = sourceRect.anchoredPosition - new Vector2(0f, offset);

        // The copy must not restart the game
        foreach (restartGame restartScript in copy.GetComponents<restartGame>())
            Object.DestroyImmediate(restartScript);

        // Remove the original button's actions, but keep its click sound
        Button button = copy.GetComponent<Button>();
        for (int i = button.onClick.GetPersistentEventCount() - 1; i >= 0; i--)
            if (!(button.onClick.GetPersistentTarget(i) is AudioSource))
                UnityEventTools.RemovePersistentListener(button.onClick, i);

        ExitGameButton exitScript = copy.AddComponent<ExitGameButton>();
        UnityEventTools.AddPersistentListener(button.onClick, exitScript.ExitGame);

        foreach (TMP_Text text in copy.GetComponentsInChildren<TMP_Text>(true))
            text.text = label;
        foreach (Text text in copy.GetComponentsInChildren<Text>(true))
            text.text = label;

        return true;
    }

    private static void ReopenScene(string path)
    {
        if (!string.IsNullOrEmpty(path))
            EditorSceneManager.OpenScene(path);
    }
}
