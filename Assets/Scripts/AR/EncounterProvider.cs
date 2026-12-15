using Mothlight.Core;
using Mothlight.Data;
using UnityEngine;

namespace Mothlight.AR
{
    public class EncounterProvider : MonoBehaviour
    {
        public CreatureData Creature { get; private set; }

        private void Awake()
        {
            GameManager manager = GameManager.Instance;
            if (manager == null || manager.IsTerrariumMode)
            {
                enabled = false;
                return;
            }

            Creature = manager.CurrentCreature;
            if (Creature == null && !DebugTools.Available)
            {
                manager.ReturnToMap();
                return;
            }

            if (Creature == null && manager.Bestiary != null && manager.Bestiary.Database != null)
            {
                Creature = manager.Bestiary.Database.PickRandomWeighted();
                Debug.Log($"[EncounterProvider] Сцена запущена напрямую, случайный дух: {(Creature != null ? Creature.DisplayName : "нет")}");
            }
        }
    }
}
