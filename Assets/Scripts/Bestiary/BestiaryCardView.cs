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
        [SerializeField] private Color silhouetteColor = new(0.05f, 0.05f, 0.08f, 1f);
        [SerializeField] private string unknownName = "???";
        [SerializeField] private string unknownDescription = "Этот дух ещё не пойман.";

        public void Bind(CreatureData creature, int catchCount)
        {
            bool unlocked = catchCount > 0;

            iconImage.sprite = creature.Icon;
            iconImage.enabled = creature.Icon != null;
            iconImage.color = unlocked ? Color.white : silhouetteColor;
            unknownMark.SetActive(!unlocked);

            string when = $"Появляется: {TimeOfDay.Describe(creature.ActiveTimes)}";
            nameText.text = unlocked ? creature.DisplayName : unknownName;
            descriptionText.text = (unlocked ? creature.BestiaryDescription : unknownDescription) + "\n\n" + when;
            string species = string.IsNullOrEmpty(creature.Species) ? string.Empty : $"{creature.Species} · ";
            footerText.text = unlocked
                ? $"{species}{RarityDisplayNames.Get(creature.Rarity)} · поймано: {catchCount}"
                : RarityDisplayNames.Get(creature.Rarity);
        }
    }
}
