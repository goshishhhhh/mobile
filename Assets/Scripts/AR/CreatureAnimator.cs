using System.Collections.Generic;
using UnityEngine;

namespace Mothlight.AR
{
    public class CreatureAnimator : MonoBehaviour
    {
        private const float FullCircle = Mathf.PI * 2f;
        private const string WingKey = "Wing";
        private const string AntennaKey = "Antenna";
        private const string LegKey = "Leg";

        [Header("Крылья")]
        [Tooltip("Размах взмаха в каждую сторону, градусы.")]
        [SerializeField] private float wingAmplitude = 26f;
        [Tooltip("Взмахов в секунду.")]
        [SerializeField] private float wingFrequency = 2.4f;
        [SerializeField] private float hindWingLag = 0.7f;

        [Header("Усики")]
        [SerializeField] private float antennaAmplitude = 7f;
        [SerializeField] private float antennaFrequency = 0.9f;

        [Header("Лапки")]
        [SerializeField] private float legAmplitude = 5f;
        [SerializeField] private float legFrequency = 1.1f;

        private enum Kind
        {
            Wing,
            Antenna,
            Leg
        }

        private struct Part
        {
            public Transform Transform;
            public Quaternion BaseRotation;
            public Kind Kind;
            public float Side;
            public float Phase;
        }

        private readonly List<Part> parts = new();

        private void Start()
        {
            int legIndex = 0;
            foreach (Transform child in GetComponentsInChildren<Transform>(true))
            {
                if (child == transform)
                {
                    continue;
                }

                Kind? kind = Classify(child.name);
                if (kind == null)
                {
                    continue;
                }

                float side = child.localPosition.x >= 0f ? 1f : -1f;
                float phase = kind == Kind.Leg ? (legIndex++ % 2) * Mathf.PI : child.name.Contains("Hind") ? hindWingLag : 0f;
                if (kind == Kind.Antenna)
                {
                    phase = side > 0f ? 0f : 1.3f;
                }

                parts.Add(new Part { Transform = child, BaseRotation = child.localRotation, Kind = kind.Value, Side = side, Phase = phase });
            }
        }

        private void LateUpdate()
        {
            float time = Time.time;
            for (int i = 0; i < parts.Count; i++)
            {
                Part part = parts[i];
                if (part.Transform == null)
                {
                    continue;
                }

                switch (part.Kind)
                {
                    case Kind.Wing:
                    {
                        float angle = Mathf.Sin(time * wingFrequency * FullCircle + part.Phase) * wingAmplitude;
                        part.Transform.localRotation = Quaternion.AngleAxis(part.Side * angle, Vector3.up) * part.BaseRotation;
                        break;
                    }
                    case Kind.Antenna:
                    {
                        float swing = Mathf.Sin(time * antennaFrequency * FullCircle + part.Phase) * antennaAmplitude;
                        float nod = Mathf.Cos(time * antennaFrequency * 0.7f * FullCircle + part.Phase) * antennaAmplitude * 0.6f;
                        part.Transform.localRotation = Quaternion.Euler(nod, 0f, part.Side * swing) * part.BaseRotation;
                        break;
                    }
                    default:
                    {
                        float angle = Mathf.Sin(time * legFrequency * FullCircle + part.Phase) * legAmplitude;
                        part.Transform.localRotation = Quaternion.AngleAxis(part.Side * angle, Vector3.forward) * part.BaseRotation;
                        break;
                    }
                }
            }
        }

        private static Kind? Classify(string objectName)
        {
            if (objectName.Contains("Drop"))
            {
                return null;
            }

            if (objectName.Contains(WingKey))
            {
                return Kind.Wing;
            }

            if (objectName.Contains(AntennaKey))
            {
                return Kind.Antenna;
            }

            return objectName.Contains(LegKey) ? Kind.Leg : null;
        }
    }
}
