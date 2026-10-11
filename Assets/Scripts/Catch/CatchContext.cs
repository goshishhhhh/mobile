using Mothlight.AR;
using Mothlight.Data;
using UnityEngine;

namespace Mothlight.Catch
{
    public class CatchContext
    {
        private readonly CatchController controller;

        public CatchContext(CatchController controller, CatchFeedback feedback, CatchScreenEffects effects,
            RuneDrawer drawer, CreatureView view, Transform cameraTransform, CreatureData creature, RuneType fallbackRune)
        {
            this.controller = controller;
            Feedback = feedback;
            Effects = effects;
            Drawer = drawer;
            View = view;
            CameraTransform = cameraTransform;
            Creature = creature;
            FallbackRune = fallbackRune;
        }

        public CatchFeedback Feedback { get; }
        public CatchScreenEffects Effects { get; }
        public RuneDrawer Drawer { get; }
        public CreatureView View { get; }
        public Transform CameraTransform { get; }
        public CreatureData Creature { get; }
        public RuneType FallbackRune { get; }

        public bool IsActive => controller.IsActive;

        public void ForceEscape(string message, bool explode = false) => controller.ForceEscape(message, explode);

        public void RefreshStatus() => controller.RefreshStatus();
    }
}
