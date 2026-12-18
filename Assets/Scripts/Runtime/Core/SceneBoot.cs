using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LastDelivery.Core
{
    /// <summary>
    /// Picks the start scene from the command line: <c>-ld-scene Foundation_Weather</c> opens that
    /// test scene instead of the first one in the build. Also resets scene-wide static state on every
    /// scene load so restarts start clean.
    /// </summary>
    public static class SceneBoot
    {
        public const string SceneArgument = "-ld-scene";

        /// <summary>True during the one frame the first scene runs before switching to the requested one.</summary>
        public static bool IsSwitching { get; private set; }

        /// <summary>Raised on every scene load, after the scene's Awake and OnEnable, before Start.</summary>
        public static event Action SceneStarting;

        public static string RequestedScene(string[] args)
        {
            for (int i = 0; i < args.Length - 1; i++)
                if (string.Equals(args[i], SceneArgument, StringComparison.OrdinalIgnoreCase))
                    return args[i + 1];
            return null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void BeforeFirstScene()
        {
            IsSwitching = false;
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            // Nothing is subscribed yet, so this also clears listeners left over when the editor
            // enters play mode without a domain reload.
            Combat.CombatEvents.Reset();
            ResetStatics();
            if (Application.isEditor)
                return; // in the editor, play the open scene
            string requested = RequestedScene(Environment.GetCommandLineArgs());
            if (string.IsNullOrEmpty(requested))
                return;
            if (SceneUtility.GetBuildIndexByScenePath(requested) < 0 && FindByName(requested) < 0)
            {
                Debug.LogError($"[SceneBoot] No scene '{requested}' in the build.");
                return;
            }
            IsSwitching = true;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void AfterFirstScene()
        {
            if (!IsSwitching)
                return;
            string requested = RequestedScene(Environment.GetCommandLineArgs());
            int index = FindByName(requested);
            if (index < 0)
                index = SceneUtility.GetBuildIndexByScenePath(requested);
            if (index == SceneManager.GetActiveScene().buildIndex)
            {
                IsSwitching = false;
                return;
            }
            Debug.Log($"[SceneBoot] Loading '{requested}' (build index {index}).");
            SceneManager.LoadScene(index);
        }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (mode != LoadSceneMode.Single)
                return;
            if (IsSwitching && scene.buildIndex != 0)
                IsSwitching = false;
            ResetStatics();
            SceneStarting?.Invoke();
        }

        // Not CombatEvents: sceneLoaded runs after the new scene's OnEnable, which subscribes to them.
        // Objects unsubscribe themselves in OnDisable, so there's nothing stale to clear there.
        static void ResetStatics()
        {
            AI.AttackTokens.Reset();
            UI.Subtitles.Clear();
            UI.Barks.Reset();
            Weather.WeatherState.Reset();
        }

        public static int FindByName(string name)
        {
            if (string.IsNullOrEmpty(name))
                return -1;
            for (int i = 0; i < SceneManager.sceneCountInBuildSettings; i++)
            {
                string path = SceneUtility.GetScenePathByBuildIndex(i);
                if (string.Equals(System.IO.Path.GetFileNameWithoutExtension(path), name, StringComparison.OrdinalIgnoreCase))
                    return i;
            }
            return -1;
        }

        public static void Restart() => SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);

        public static void LoadNext()
        {
            int count = SceneManager.sceneCountInBuildSettings;
            if (count > 0)
                SceneManager.LoadScene((SceneManager.GetActiveScene().buildIndex + 1) % count);
        }
    }
}
