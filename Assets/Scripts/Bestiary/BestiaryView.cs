using Mothlight.Core;
using Mothlight.Data;
using Mothlight.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Mothlight.Bestiary
{
    public class BestiaryView : MonoBehaviour
    {
        [SerializeField] private GameObject root;
        [SerializeField] private Transform grid;
        [SerializeField] private BestiaryCardView cardPrefab;
        [SerializeField] private TMP_Text progressText;
        [SerializeField] private Button closeButton;

        public bool IsOpen => PanelAnimator.IsVisible(root);

        private void Awake()
        {
            closeButton.onClick.AddListener(Close);
            root.SetActive(false);
        }

        public void Open()
        {
            BestiaryService bestiary = GameManager.Instance != null ? GameManager.Instance.Bestiary : null;
            if (bestiary == null)
            {
                Debug.LogError("[BestiaryView] Нет BestiaryService — проверьте префаб GameRoot.");
                return;
            }

            Rebuild(bestiary);
            root.SetActive(true);
        }

        public void Close()
        {
            PanelAnimator.Hide(root);
        }

        private void Rebuild(BestiaryService bestiary)
        {
            for (int i = grid.childCount - 1; i >= 0; i--)
            {
                Destroy(grid.GetChild(i).gameObject);
            }

            foreach (CreatureData creature in bestiary.Database.Creatures)
            {
                if (creature == null)
                {
                    continue;
                }

                BestiaryCardView card = Instantiate(cardPrefab, grid);
                card.Bind(creature, bestiary.GetCatchCount(creature));
            }

            progressText.text = $"Открыто {bestiary.UnlockedCount} из {bestiary.TotalCount}   ·   Фонарь: ур. {bestiary.LanternLevel}";
        }
    }
}
