using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Mothlight.UI
{
    public class TutorialView : MonoBehaviour
    {
        [Serializable]
        public class Page
        {
            public string title;
            [TextArea(3, 8)] public string body;
        }

        [SerializeField] private GameObject root;
        [SerializeField] private TMP_Text titleText;
        [SerializeField] private TMP_Text bodyText;
        [SerializeField] private TMP_Text counterText;
        [SerializeField] private Button nextButton;
        [SerializeField] private TMP_Text nextLabel;
        [SerializeField] private Button skipButton;
        [SerializeField] private Image[] dots;
        [SerializeField] private Color dotActiveColor = new(1f, 0.78f, 0.35f, 1f);
        [SerializeField] private Color dotIdleColor = new(1f, 1f, 1f, 0.25f);
        [SerializeField] private string nextText = "Дальше";
        [SerializeField] private string lastText = "Понятно, играем";
        [SerializeField] private Page[] pages;

        private int index;
        private Action onClosed;

        public bool IsOpen => PanelAnimator.IsVisible(root);

        private void Awake()
        {
            nextButton.onClick.AddListener(Next);
            skipButton.onClick.AddListener(Close);
            root.SetActive(false);
        }

        public void Open(Action closed = null)
        {
            onClosed = closed;
            index = 0;
            ShowPage();
            PanelAnimator.Show(root);
        }

        public void Close()
        {
            PanelAnimator.Hide(root);
            Action callback = onClosed;
            onClosed = null;
            callback?.Invoke();
        }

        private void Next()
        {
            if (index >= pages.Length - 1)
            {
                Close();
                return;
            }

            index++;
            ShowPage();
        }

        private void ShowPage()
        {
            Page page = pages[index];
            titleText.text = page.title;
            bodyText.text = page.body;
            counterText.text = $"{index + 1} / {pages.Length}";
            bool last = index >= pages.Length - 1;
            nextLabel.text = last ? lastText : nextText;
            skipButton.gameObject.SetActive(!last);

            for (int i = 0; i < dots.Length; i++)
            {
                dots[i].color = i == index ? dotActiveColor : dotIdleColor;
            }
        }
    }
}
