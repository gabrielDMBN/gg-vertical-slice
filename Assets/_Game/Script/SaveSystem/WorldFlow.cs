using System;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class WorldFlow
{
    internal enum TutorialStage { Intro, LassoTalk, LassoReady, FpsTalk, FpsReady, DuelTalk, DuelReady, CityReady }

    private const string SaveKey = "GuavaTown.Progress.v1";

    [Serializable]
    private sealed class Progress
    {
        public bool tutorialComplete;
        public string cityEntrance;
        public TutorialStage tutorialStage;
        public bool fpsBeforeDuel;
        public bool duelWonInLegacyTutorial;
        public bool heardTutorialFarewell;
    }

    private sealed class Attempt
    {
        public string origin;
        public string entrance;
        public string destination;
        public bool advancedTutorial;
    }

    private static WorldFlowSettings settings;
    private static Progress progress;
    private static Attempt attempt;
    private static bool hasSavedProgress;
    private static bool completingTutorial;
    private static string arrivalScene;
    private static string arrivalEntrance;
    private static int? tutorialReturnFromPoint;

    internal static TutorialStage TutorialProgress =>
        progress.tutorialComplete ? TutorialStage.CityReady : progress.tutorialStage;
    internal static bool HasHeardTutorialFarewell => progress.heardTutorialFarewell || progress.tutorialComplete;
    public static bool IsLoading => SceneTransition.IsBusy;
    internal static bool HasSavedProgress => hasSavedProgress;
    internal static bool IsMainMenu => IsMainMenuScene(SceneManager.GetActiveScene());
    internal static bool IsMainMenuScene(Scene scene) => settings != null && scene.path == settings.mainMenuScene;
    public static bool CanCompleteTutorial => settings != null && !IsLoading
        && IsTutorialScene(SceneManager.GetActiveScene()) && TutorialProgress == TutorialStage.CityReady
        && HasHeardTutorialFarewell;
    public static bool CanReturnFromMinigame => attempt != null && !IsLoading
        && SceneManager.GetActiveScene().path == attempt.destination;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reset()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        settings = null;
        progress = new Progress();
        hasSavedProgress = false;
        ClearTravelState();
    }

    private static void ClearTravelState()
    {
        attempt = null;
        completingTutorial = false;
        arrivalScene = null;
        arrivalEntrance = null;
        tutorialReturnFromPoint = null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Initialize()
    {
        settings = Resources.Load<WorldFlowSettings>("WorldFlowSettings");
        string json = PlayerPrefs.GetString(SaveKey);
        if (!string.IsNullOrEmpty(json))
        {
            try
            {
                var savedProgress = JsonUtility.FromJson<Progress>(json);
                if (savedProgress != null)
                {
                    progress = savedProgress;
                    hasSavedProgress = true;
                    if (!progress.fpsBeforeDuel)
                        MigrateTutorialOrder();
                }
            }
            catch (ArgumentException error) { Debug.LogWarning($"Could not read Guava Town progress: {error.Message}"); }
        }
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private static void MigrateTutorialOrder()
    {
        // Checkpoints 3–6 were saved with Duel before FPS.
        int savedStage = (int)progress.tutorialStage;
        if (savedStage is >= 3 and <= 6)
        {
            progress.duelWonInLegacyTutorial = savedStage >= 5;
            progress.tutorialStage = savedStage == 6 ? TutorialStage.FpsReady : TutorialStage.FpsTalk;
        }
        Save();
    }

    public static bool CanLoad(string scene) =>
        !string.IsNullOrWhiteSpace(scene) && Application.CanStreamedLevelBeLoaded(scene);

    internal static bool LoadSavedWorld(Action onLoadStarted = null)
    {
        if (IsLoading)
            return false;

        if (settings == null)
        {
            Debug.LogError("WorldFlowSettings is missing from Resources.");
            return false;
        }
        if (progress.tutorialComplete && TryLoad(settings.cityScene, () =>
        {
            arrivalScene = settings.cityScene;
            arrivalEntrance = progress.cityEntrance;
            onLoadStarted?.Invoke();
        }))
            return true;
        if (TryLoad(settings.tutorialScene, onLoadStarted))
            return true;

        Debug.LogError("Could not load the configured tutorial scene.");
        return false;
    }

    internal static bool TryReturnToMainMenu()
    {
        return settings != null && !IsMainMenu && TryLoad(settings.mainMenuScene, ClearTravelState);
    }

    internal static bool TryResetSave()
    {
        if (settings == null || IsLoading)
            return false;

        if (!IsMainMenu)
            return TryLoad(settings.tutorialScene, ClearSave);

        ClearSave();
        return true;
    }

    private static void ClearSave()
    {
        progress = new Progress();
        hasSavedProgress = false;
        ClearTravelState();
        PlayerPrefs.DeleteKey(SaveKey);
        foreach (Mission mission in settings.missionsWithRecords)
        {
            if (mission != null)
                mission.ClearRecord();
        }
        PlayerPrefs.Save();
    }

    internal static void RecordTutorialFarewell()
    {
        if (!IsTutorialScene(SceneManager.GetActiveScene()) ||
            TutorialProgress != TutorialStage.CityReady || HasHeardTutorialFarewell)
            return;

        progress.heardTutorialFarewell = true;
        Save();
    }

    public static bool CompleteTutorial()
    {
        return CanCompleteTutorial && TryLoad(settings.cityScene, () =>
        {
            completingTutorial = !progress.tutorialComplete;
            arrivalScene = settings.cityScene;
        });
    }

    public static bool TryStartMission(string destination, MissionInteraction entrance, PlayerMovement player,
        Action onLoadStarted = null)
    {
        Scene origin = SceneManager.GetActiveScene();
        if (attempt != null || entrance == null || entrance.gameObject.scene != origin
            || !CanLoad(origin.path) || FindEntrance(origin, entrance.EntranceId) != entrance
            || !entrance.TryGetReturnPoint(player, out _))
        {
            Debug.LogWarning("The mission needs a unique Entrance ID and a Return Point outside its trigger.", entrance);
            return false;
        }

        if (IsTutorialScene(origin) && !CanPlayTutorialMission(entrance.EntranceId))
            return false;

        string destinationPath = null;
        for (int index = 0; index < SceneManager.sceneCountInBuildSettings; index++)
        {
            string path = SceneUtility.GetScenePathByBuildIndex(index);
            if (path == destination || System.IO.Path.GetFileNameWithoutExtension(path) == destination)
            {
                destinationPath = path;
                break;
            }
        }
        if (destinationPath == origin.path)
            return false;

        string entranceId = entrance.EntranceId;
        return TryLoad(destinationPath, () =>
        {
            attempt = new Attempt { origin = origin.path, entrance = entranceId, destination = destinationPath };
            if (settings != null && progress.tutorialComplete && origin.path == settings.cityScene)
            {
                progress.cityEntrance = entranceId;
                Save();
            }
            onLoadStarted?.Invoke();
        });
    }

    public static bool TryRestartMinigame(string scenePath, Action onLoadStarted = null) =>
        TryLoad(scenePath, onLoadStarted);

    internal static bool IsTutorialScene(Scene scene) => settings != null && scene.path == settings.tutorialScene;
    internal static bool IsCityScene(Scene scene) => settings != null && scene.path == settings.cityScene;

    private static int MissionPoint(string entranceId) => entranceId switch
    {
        "tutorial-lasso" => 1,
        "tutorial-shooting" => 2,
        "tutorial-duel" => 3,
        _ => 0
    };

    internal static bool CanPlayTutorialMission(string entranceId)
    {
        int point = MissionPoint(entranceId);
        if (entranceId == "tutorial-duel" && progress.duelWonInLegacyTutorial)
            return true;
        return point > 0 && (int)TutorialProgress >= point * 2;
    }

    internal static void AdvanceTutorial(TutorialStage expected, TutorialStage next)
    {
        if (TutorialProgress != expected)
            return;

        progress.tutorialStage = next;
        Save();
    }

    internal static void ReportTutorialVictory(Scene scene)
    {
        if (attempt == null || settings == null || attempt.origin != settings.tutorialScene ||
            scene.path != attempt.destination)
            return;

        int point = MissionPoint(attempt.entrance);
        TutorialStage expected = (TutorialStage)(point * 2);
        if (point == 0 || TutorialProgress != expected)
            return;

        TutorialStage next = expected == TutorialStage.FpsReady && progress.duelWonInLegacyTutorial
            ? TutorialStage.CityReady
            : (TutorialStage)(point * 2 + 1);
        AdvanceTutorial(expected, next);
        attempt.advancedTutorial = true;
    }

    internal static int? ConsumeTutorialReturnPoint()
    {
        int? point = tutorialReturnFromPoint;
        tutorialReturnFromPoint = null;
        return point;
    }

    public static bool TryReturnFromMinigame(Action onLoadStarted = null)
    {
        if (!CanReturnFromMinigame)
            return false;

        return TryLoad(attempt.origin, () =>
        {
            arrivalScene = attempt.origin;
            arrivalEntrance = attempt.entrance;
            if (settings != null && attempt.origin == settings.tutorialScene)
                tutorialReturnFromPoint = attempt.advancedTutorial ? MissionPoint(attempt.entrance) : 0;
            attempt = null;
            onLoadStarted?.Invoke();
        });
    }

    private static bool TryLoad(string scene, Action onLoadStarted = null) =>
        SceneTransition.TryLoad(scene, onLoadStarted);

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode != LoadSceneMode.Single)
            return;

        if (scene.path != arrivalScene)
            return;

        PlacePlayer(scene, arrivalEntrance);
        arrivalScene = null;
        arrivalEntrance = null;
        if (completingTutorial)
        {
            completingTutorial = false;
            progress.tutorialComplete = true;
            progress.cityEntrance = null;
            Save();
        }
    }

    private static void PlacePlayer(Scene scene, string entranceId)
    {
        PlayerMovement player = null;
        CityArrival cityArrival = null;
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            player ??= root.GetComponentInChildren<PlayerMovement>();
            cityArrival ??= root.GetComponentInChildren<CityArrival>();
        }
        if (player == null)
        {
            Debug.LogError($"No active exploration player in {scene.path}.");
            return;
        }

        MissionInteraction entrance = FindEntrance(scene, entranceId);
        if (entrance != null && entrance.TryGetReturnPoint(player, out Transform point))
            player.Teleport(point);
        else if (cityArrival != null)
            player.Teleport(cityArrival.transform);
    }

    private static MissionInteraction FindEntrance(Scene scene, string id)
    {
        if (string.IsNullOrWhiteSpace(id))
            return null;

        MissionInteraction match = null;
        foreach (GameObject root in scene.GetRootGameObjects())
        foreach (MissionInteraction entrance in root.GetComponentsInChildren<MissionInteraction>())
        {
            if (entrance.EntranceId != id)
                continue;
            if (match != null)
                return null;
            match = entrance;
        }
        return match;
    }

    private static void Save()
    {
        progress.fpsBeforeDuel = true;
        PlayerPrefs.SetString(SaveKey, JsonUtility.ToJson(progress));
        PlayerPrefs.Save();
        hasSavedProgress = true;
    }
}
