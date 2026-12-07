using System;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class WorldFlow
{
    private const string SaveKey = "GuavaTown.Progress.v1";

    [Serializable]
    private sealed class Progress
    {
        public bool tutorialComplete;
        public string cityEntrance;
    }

    private sealed class Attempt
    {
        public string origin;
        public string entrance;
        public string destination;
    }

    private static WorldFlowSettings settings;
    private static Progress progress;
    private static Attempt attempt;
    private static bool loading;
    private static bool completingTutorial;
    private static string arrivalScene;
    private static string arrivalEntrance;

    public static bool IsLoading => loading;
    public static bool CanCompleteTutorial => settings != null && !loading
        && SceneManager.GetActiveScene().path == settings.tutorialScene;
    public static bool CanReturnFromMinigame => attempt != null && !loading
        && SceneManager.GetActiveScene().path == attempt.destination;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reset()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        settings = null;
        progress = new Progress();
        attempt = null;
        loading = false;
        completingTutorial = false;
        arrivalScene = null;
        arrivalEntrance = null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Initialize()
    {
        settings = Resources.Load<WorldFlowSettings>("WorldFlowSettings");
        string json = PlayerPrefs.GetString(SaveKey);
        if (!string.IsNullOrEmpty(json))
        {
            try { progress = JsonUtility.FromJson<Progress>(json) ?? new Progress(); }
            catch (ArgumentException error) { Debug.LogWarning($"Could not read Guava Town progress: {error.Message}"); }
        }
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    public static bool CanLoad(string scene) =>
        !string.IsNullOrWhiteSpace(scene) && Application.CanStreamedLevelBeLoaded(scene);

    internal static void LoadSavedWorld()
    {
        if (settings == null)
        {
            Debug.LogError("WorldFlowSettings is missing from Resources.");
            return;
        }
        if (progress.tutorialComplete && TryLoad(settings.cityScene))
        {
            arrivalScene = settings.cityScene;
            arrivalEntrance = progress.cityEntrance;
        }
        else if (!TryLoad(settings.tutorialScene))
            Debug.LogError("Could not load the configured tutorial scene.");
    }

    public static bool CompleteTutorial()
    {
        if (!CanCompleteTutorial || !TryLoad(settings.cityScene))
            return false;

        completingTutorial = !progress.tutorialComplete;
        arrivalScene = settings.cityScene;
        return true;
    }

    public static bool TryStartMission(string destination, MissionInteraction entrance, PlayerMovement player)
    {
        Scene origin = SceneManager.GetActiveScene();
        if (attempt != null || entrance == null || entrance.gameObject.scene != origin
            || !CanLoad(origin.path) || FindEntrance(origin, entrance.EntranceId) != entrance
            || !entrance.TryGetReturnPoint(player, out _))
        {
            Debug.LogWarning("The mission needs a unique Entrance ID and a Return Point outside its trigger.", entrance);
            return false;
        }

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
        if (destinationPath == origin.path || !TryLoad(destinationPath))
            return false;

        attempt = new Attempt { origin = origin.path, entrance = entrance.EntranceId, destination = destinationPath };
        if (settings != null && progress.tutorialComplete && origin.path == settings.cityScene)
        {
            progress.cityEntrance = attempt.entrance;
            Save();
        }
        return true;
    }

    public static bool TryRestartMinigame(string scenePath) => TryLoad(scenePath);

    public static bool TryReturnFromMinigame()
    {
        if (!CanReturnFromMinigame || !TryLoad(attempt.origin))
            return false;

        arrivalScene = attempt.origin;
        arrivalEntrance = attempt.entrance;
        attempt = null;
        return true;
    }

    private static bool TryLoad(string scene)
    {
        if (loading || !CanLoad(scene))
            return false;
        loading = true;
        try
        {
            if (SceneManager.LoadSceneAsync(scene) != null)
                return true;
        }
        catch (Exception error)
        {
            Debug.LogException(error);
        }
        loading = false;
        return false;
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode != LoadSceneMode.Single)
            return;

        loading = false;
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
        PlayerPrefs.SetString(SaveKey, JsonUtility.ToJson(progress));
        PlayerPrefs.Save();
    }
}
