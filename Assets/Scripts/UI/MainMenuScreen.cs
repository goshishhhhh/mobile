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
            Button terrariumButton = CreateTerrariumButton();
            bestiaryButton.onClick.AddListener(() => GameManager.Instance.UI.OpenBestiary());
            settingsButton.onClick.AddListener(() => GameManager.Instance.UI.OpenSettings());
            quitButton.onClick.AddListener(() => GameManager.Instance.UI.ConfirmQuit());

            ArrangeButton(playButton, 110f);
            ArrangeButton(terrariumButton, 2f);
            ArrangeButton(bestiaryButton, -106f);
            ArrangeButton(settingsButton, -214f);
            ArrangeButton(quitButton, -322f);
        }

        private Button CreateTerrariumButton()
        {
            if (bestiaryButton == null)
            {
                return null;
            }

            GameObject clone = Instantiate(bestiaryButton.gameObject, bestiaryButton.transform.parent);
            clone.name = "TerrariumButton";
            if (playButton != null)
            {
                clone.transform.SetSiblingIndex(playButton.transform.GetSiblingIndex() + 1);
            }

            Button btn = clone.GetComponent<Button>();
            btn.onClick = new Button.ButtonClickedEvent();
            btn.onClick.AddListener(() => GameManager.Instance.StartTerrarium());

            TMP_Text label = clone.GetComponentInChildren<TMP_Text>(true);
            if (label != null)
            {
                label.text = "AR-Террариум";
            }

            return btn;
        }

        private static void ArrangeButton(Button button, float y)
        {
            if (button == null)
            {
                return;
            }

            if (button.transform is RectTransform rect)
            {
                rect.sizeDelta = new Vector2(480f, 88f);
                rect.anchoredPosition = new Vector2(0f, y);
            }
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

            progressText.text = $"ур. {game.Lantern.Level}   /   {game.Bestiary.UnlockedCount} из {game.Bestiary.TotalCount}";
        }
    }
}
