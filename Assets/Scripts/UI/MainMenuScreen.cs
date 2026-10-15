using Mothlight.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Mothlight.UI
{
    public class MainMenuScreen : MonoBehaviour
    {
        [SerializeField] private Button playButton;
        [SerializeField] private Button bestiaryButton;
        [SerializeField] private Button settingsButton;
        [SerializeField] private Button quitButton;
        [SerializeField] private TMP_Text progressText;

        private void Awake()
        {
            playButton.onClick.AddListener(() => GameManager.Instance.GoToMap());
            bestiaryButton.onClick.AddListener(() => GameManager.Instance.UI.OpenBestiary());
            settingsButton.onClick.AddListener(() => GameManager.Instance.UI.OpenSettings());
            quitButton.onClick.AddListener(() => GameManager.Instance.UI.ConfirmQuit());
        }

        private void Start()
        {
            // Первый запуск: сразу объясняем, что делать
            GameManager game = GameManager.Instance;
            if (game != null && !game.Settings.TutorialSeen)
            {
                game.UI.OpenTutorial();
            }
        }

        private void Update()
        {
            GameManager game = GameManager.Instance;
            if (game == null)
            {
                return;
            }

            progressText.text = $"Фонарь ур. {game.Lantern.Level}   ·   Духов в бестиарии: {game.Bestiary.UnlockedCount} из {game.Bestiary.TotalCount}";
        }
    }
}
