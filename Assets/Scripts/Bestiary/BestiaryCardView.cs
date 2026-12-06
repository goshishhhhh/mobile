using System.Collections.Generic;
using System.Text;
using Mothlight.Catch;
using Mothlight.Data;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Mothlight.Bestiary
{
    public class BestiaryCardView : MonoBehaviour
    {
        [SerializeField] private Image iconImage;
        [SerializeField] private GameObject unknownMark;
        [SerializeField] private TMP_Text nameText;
        [SerializeField] private TMP_Text descriptionText;
        [SerializeField] private TMP_Text footerText;

        [Header("Непойманный вид")]
        [SerializeField] private Color silhouetteColor = new(0.24f, 0.28f, 0.42f, 0.96f);
        [SerializeField] private string unknownName = "???";
        [SerializeField] private string unknownDescription = "Этот дух ещё не пойман.";

        public void Bind(CreatureData creature, int catchCount)
        {
            bool unlocked = catchCount > 0;

            iconImage.sprite = creature.Icon;
            iconImage.enabled = creature.Icon != null;
            iconImage.color = unlocked ? Color.white : silhouetteColor;
            unknownMark.SetActive(!unlocked);

            string when = TimeOfDay.Describe(creature.ActiveTimes);
            nameText.text = unlocked ? creature.DisplayName : unknownName;
            if (unlocked)
            {
                string runeLine = FormatRunes(creature.RuneSequence);
                descriptionText.text = $"{creature.BestiaryDescription}\n\n{runeLine}\n<color=#A8AEC4>{when}</color>";
            }
            else
            {
                descriptionText.text = $"{unknownDescription}\n\n<color=#A8AEC4>{when}</color>";
            }

            footerText.text = unlocked
                ? $"{RarityDisplayNames.Get(creature.Rarity)}   x{catchCount}"
                : RarityDisplayNames.Get(creature.Rarity);
        }

        private static string FormatRunes(IReadOnlyList<RuneType> sequence)
        {
            if (sequence == null || sequence.Count == 0)
            {
                return string.Empty;
            }

            if (sequence.Count == 1)
            {
                return $"<color=#FFCB57>Руна: {RuneDisplayNames.Get(sequence[0])}</color>";
            }

            var sb = new StringBuilder("<color=#FFCB57>Руны: ");
            for (int i = 0; i < sequence.Count; i++)
            {
                if (i > 0)
                {
                    sb.Append(", ");
                }

                sb.Append(RuneDisplayNames.Get(sequence[i]));
            }

            sb.Append("</color>");
            return sb.ToString();
        }
    }
}
