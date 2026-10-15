using Mothlight.Bestiary;
using Mothlight.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Mothlight.UI
{
    public class GameUI : MonoBehaviour
    {
        [SerializeField] private BestiaryView bestiary;
        [SerializeField] private SettingsView settings;
        [SerializeField] private TutorialView tutorial;
        [SerializeField] private MessageDialog dialog;

        public MessageDialog Dialog => dialog;

        public bool HasOpenWindow => dialog.IsOpen || tutorial.IsOpen || settings.IsOpen || bestiary.IsOpen;

        public void OpenBestiary() => bestiary.Open();

        public void OpenSettings() => settings.Open();

        public void OpenTutorial() => tutorial.Open(() => GameManager.Instance.Settings.TutorialSeen = true);

        public void ShowError(string title, string message) => dialog.Show(title, message);

        public void CloseAll()
        {
            if (dialog.IsOpen)
            {
                dialog.Dismiss();
            }

            if (tutorial.IsOpen)
            {
                tutorial.Close();
            }

            settings.Close();
            bestiary.Close();
        }

        public void ConfirmQuit()
        {
            dialog.Show("Выйти из игры?", "Прогресс сохранён.", "Выйти", Application.Quit, "Остаться");
        }

        private void Update()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null || !keyboard.escapeKey.wasPressedThisFrame)
            {
                return;
            }

            if (dialog.IsOpen)
            {
                dialog.Dismiss();
            }
            else if (tutorial.IsOpen)
            {
                tutorial.Close();
            }
            else if (settings.IsOpen)
            {
                settings.Close();
            }
            else if (bestiary.IsOpen)
            {
                bestiary.Close();
            }
            else
            {
                GameManager.Instance.HandleBack();
            }
        }
    }
}
