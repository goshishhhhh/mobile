using System;
using Mothlight.Data;
using Mothlight.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Mothlight.Bestiary
{
    public class CatchResultPopup : MonoBehaviour
    {
        [SerializeField] private GameObject root;
        [SerializeField] private TMP_Text titleText;
        [SerializeField] private BestiaryCardView card;
        [SerializeField] private TMP_Text rewardText;
        [SerializeField] private Button continueButton;

        [SerializeField] private string newCreatureTitle = "Новый дух в бестиарии!";
        [SerializeField] private string repeatCatchTitle = "Дух пойман снова";

        private Action onContinue;

        public bool IsOpen => PanelAnimator.IsVisible(root);

        private void Awake()
        {
            continueButton.onClick.AddListener(OnContinueClicked);
            root.SetActive(false);
        }

        public void Show(CreatureData creature, CatchRegistration registration, Action continueCallback)
        {
            onContinue = continueCallback;
            titleText.text = registration.IsNewSpecies ? newCreatureTitle : repeatCatchTitle;
            card.Bind(creature, registration.CatchCount);

            rewardText.text = registration.LeveledUp
                ? $"+{registration.XpGained} опыта · Фонарь достиг уровня {registration.LanternLevel}!"
                : $"+{registration.XpGained} опыта фонаря";

            root.SetActive(true);
        }

        private void OnContinueClicked()
        {
            PanelAnimator.Hide(root);
            Action callback = onContinue;
            onContinue = null;
            callback?.Invoke();
        }
    }
}
