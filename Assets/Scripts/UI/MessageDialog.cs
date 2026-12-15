using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Mothlight.UI
{
    public class MessageDialog : MonoBehaviour
    {
        [SerializeField] private GameObject root;
        [SerializeField] private TMP_Text titleText;
        [SerializeField] private TMP_Text messageText;
        [SerializeField] private Button primaryButton;
        [SerializeField] private TMP_Text primaryLabel;
        [SerializeField] private Button secondaryButton;
        [SerializeField] private TMP_Text secondaryLabel;
        [SerializeField] private string defaultPrimaryLabel = "Понятно";

        private Action onPrimary;
        private Action onSecondary;

        public bool IsOpen => PanelAnimator.IsVisible(root);

        private void Awake()
        {
            primaryButton.onClick.AddListener(() => CloseWith(onPrimary));
            secondaryButton.onClick.AddListener(() => CloseWith(onSecondary));
            root.SetActive(false);
        }

        public void Show(string title, string message, string primary = null, Action primaryAction = null,
            string secondary = null, Action secondaryAction = null)
        {
            titleText.text = title;
            messageText.text = message;
            primaryLabel.text = string.IsNullOrEmpty(primary) ? defaultPrimaryLabel : primary;
            onPrimary = primaryAction;

            bool hasSecondary = !string.IsNullOrEmpty(secondary);
            secondaryButton.gameObject.SetActive(hasSecondary);
            secondaryLabel.text = secondary ?? string.Empty;
            onSecondary = secondaryAction;

            PanelAnimator.Show(root);
        }

        public void Dismiss()
        {
            CloseWith(secondaryButton.gameObject.activeSelf ? onSecondary : onPrimary);
        }

        private void CloseWith(Action action)
        {
            PanelAnimator.Hide(root);
            onPrimary = null;
            onSecondary = null;
            action?.Invoke();
        }
    }
}
