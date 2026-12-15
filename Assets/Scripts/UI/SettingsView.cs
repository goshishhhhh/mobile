using Mothlight.Core;
using System.Collections.Generic;
using Mothlight.Data;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Mothlight.UI
{
    public class SettingsView : MonoBehaviour
    {
        [SerializeField] private GameObject root;
        [SerializeField] private Slider volumeSlider;
        [SerializeField] private Toggle vibrationToggle;
        [SerializeField] private Toggle debugGpsToggle;
        [SerializeField] private GameObject debugGpsHint;
        [SerializeField] private GameObject debugSection;
        [SerializeField] private TMP_Text debugInfoText;
        [SerializeField] private Button levelUpButton;
        [SerializeField] private Button summonButton;
        [SerializeField] private Button chargeButton;
        [SerializeField] private Button skyButton;
        [SerializeField] private TMP_Text skyButtonLabel;
        [SerializeField] private Button howToPlayButton;
        [SerializeField] private Button resetProgressButton;
        [SerializeField] private Button closeButton;

        private bool isRefreshing;
        private int summonIndex;

        public bool IsOpen => PanelAnimator.IsVisible(root);

        private void Awake()
        {
            volumeSlider.onValueChanged.AddListener(v => Apply(() => Game.Settings.Volume = v));
            vibrationToggle.onValueChanged.AddListener(v => Apply(() =>
            {
                Game.Settings.Vibration = v;
                if (v)
                {
                    Game.Settings.Vibrate(HapticPattern.Click);
                }
            }));
            debugGpsToggle.onValueChanged.AddListener(v => Apply(() => Game.Settings.DebugGps = v));
            levelUpButton.onClick.AddListener(OnLevelUp);
            summonButton.onClick.AddListener(OnSummonNext);
            chargeButton.onClick.AddListener(OnCharge);
            skyButton.onClick.AddListener(OnSkyCycle);
            howToPlayButton.onClick.AddListener(() => Game.UI.OpenTutorial());
            resetProgressButton.onClick.AddListener(OnResetProgress);
            closeButton.onClick.AddListener(Close);
            root.SetActive(false);
        }

        private static GameManager Game => GameManager.Instance;

        public void Open()
        {
            Refresh();
            PanelAnimator.Show(root);
        }

        public void Close()
        {
            PanelAnimator.Hide(root);
        }

        private void Refresh()
        {
            isRefreshing = true;
            SettingsService settings = Game.Settings;
            volumeSlider.value = settings.Volume;
            vibrationToggle.isOn = settings.Vibration;
            debugGpsToggle.isOn = settings.DebugGps;
            isRefreshing = false;

            bool debugAvailable = DebugTools.Available;
            debugGpsToggle.gameObject.SetActive(debugAvailable);
            debugGpsHint.SetActive(debugAvailable);
            debugSection.SetActive(debugAvailable && settings.DebugGps);
            skyButtonLabel.text = $"Время суток: {Game.Sky.DebugName}";
            LanternService lantern = Game.Lantern;
            debugInfoText.text = $"Фонарь: ур. {lantern.Level}/{lantern.MaxLevel}, опыт {lantern.Xp}\n" +
                                 (Game.Location.HasPosition ? $"Координаты: {Game.Location.Position}" : "Координаты появятся на карте");
        }

        private void Apply(System.Action change)
        {
            if (isRefreshing)
            {
                return;
            }

            change();
            Refresh();
        }

        private void OnLevelUp()
        {
            if (!DebugTools.Available)
            {
                return;
            }

            Game.Lantern.DebugLevelUp();
            Refresh();
        }

        private void OnSummonNext()
        {
            if (!DebugTools.Available)
            {
                return;
            }

            IReadOnlyList<CreatureData> creatures = Game.Bestiary.Database.Creatures;
            if (creatures.Count == 0 || !Game.Location.HasPosition)
            {
                Game.UI.Dialog.Show("Не получилось", "Каталог пуст или неизвестна позиция игрока, откройте карту.");
                return;
            }

            CreatureData creature = creatures[summonIndex++ % creatures.Count];
            Game.Spawns.DebugSpawnNear(creature, Game.Location.Position);
            Game.UI.Dialog.Show("Призыв", $"{creature.DisplayName} появился рядом на карте.\nВыходит: {TimeOfDay.Describe(creature.ActiveTimes)}.");
        }

        private void OnSkyCycle()
        {
            if (DebugTools.Available)
            {
                Game.Sky.CycleDebugSky();
                Refresh();
            }
        }

        private void OnCharge()
        {
            if (DebugTools.Available)
            {
                Game.Lantern.AddCharge(Game.Lantern.MaxCharge);
                Refresh();
            }
        }

        private void OnResetProgress()
        {
            Game.UI.Dialog.Show("Сбросить прогресс?",
                "Бестиарий и уровень фонаря будут очищены. Это нельзя отменить.",
                "Сбросить", () =>
                {
                    Game.SaveService.ResetProgress();
                    Game.Spawns.Clear();
                    Game.Trail.Clear();
                    Refresh();
                },
                "Отмена");
        }
    }
}
