using UnityEngine;

namespace Mothlight.Core
{
    public static class GameBootstrap
    {
        private const string GameRootResourcePath = "GameRoot";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void CreateGameRoot()
        {
            if (GameManager.Instance != null)
            {
                return;
            }

            var prefab = Resources.Load<GameManager>(GameRootResourcePath);
            if (prefab == null)
            {
                Debug.LogError($"[GameBootstrap] Не найден префаб Resources/{GameRootResourcePath}.");
                return;
            }

            GameManager instance = Object.Instantiate(prefab);
            instance.name = prefab.name;
        }
    }
}
