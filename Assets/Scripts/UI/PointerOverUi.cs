using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Mothlight.UI
{
    public static class PointerOverUi
    {
        private static readonly List<RaycastResult> Results = new();
        private static PointerEventData pointerData;

        public static bool IsOverUi(Vector2 screenPosition)
        {
            EventSystem eventSystem = EventSystem.current;
            if (eventSystem == null)
            {
                return false;
            }

            pointerData ??= new PointerEventData(eventSystem);
            pointerData.position = screenPosition;
            Results.Clear();
            eventSystem.RaycastAll(pointerData, Results);
            foreach (RaycastResult result in Results)
            {
                if (result.gameObject.GetComponentInParent<Selectable>() != null)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
