using System;
using System.Collections;
using UnityEngine;
using Mothlight.UI;
using UnityEngine.SceneManagement;

namespace Mothlight.Core
{
    public class SceneLoader : MonoBehaviour
    {
        [SerializeField] private string menuSceneName = "MenuScene";
        [SerializeField] private string mapSceneName = "MapScene";
        [SerializeField] private string arCatchSceneName = "ARCatchScene";

        [Header("Переходы")]
        [SerializeField] private ScreenFader fader;
        [SerializeField] private float fadeOutDuration = 0.18f;
        [SerializeField] private float fadeInDuration = 0.32f;

        public event Action<string> SceneLoadStarted;
        public event Action<string> SceneLoadCompleted;
        public event Action<string> SceneLoadFailed;

        public bool IsLoading { get; private set; }

        public string MenuSceneName => menuSceneName;
        public string MapSceneName => mapSceneName;
        public string ARCatchSceneName => arCatchSceneName;

        public void LoadMenu() => Load(menuSceneName);

        public void LoadMap() => Load(mapSceneName);

        public void LoadARCatch() => Load(arCatchSceneName);

        private void Load(string sceneName)
        {
            if (IsLoading)
            {
                Debug.LogWarning($"[SceneLoader] Уже идёт загрузка, запрос '{sceneName}' пропущен.");
                return;
            }

            StartCoroutine(LoadRoutine(sceneName));
        }

        private IEnumerator LoadRoutine(string sceneName)
        {
            IsLoading = true;
            SceneLoadStarted?.Invoke(sceneName);

            if (fader != null)
            {
                yield return fader.FadeTo(1f, fadeOutDuration);
            }

            AsyncOperation operation = SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Single);
            if (operation == null)
            {
                Debug.LogError($"[SceneLoader] Сцена '{sceneName}' не найдена в Build Profiles.");
                IsLoading = false;
                SceneLoadFailed?.Invoke(sceneName);
                if (fader != null)
                {
                    fader.FadeInAsync(fadeInDuration);
                }

                yield break;
            }

            while (!operation.isDone)
            {
                yield return null;
            }

            IsLoading = false;
            SceneLoadCompleted?.Invoke(sceneName);

            if (fader != null)
            {
                fader.FadeInAsync(fadeInDuration);
            }
        }
    }
}
