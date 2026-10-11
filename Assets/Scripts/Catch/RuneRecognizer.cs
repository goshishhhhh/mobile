using System.Collections.Generic;
using UnityEngine;

namespace Mothlight.Catch
{
    public class RuneRecognizer : MonoBehaviour
    {
        [Tooltip("Сколько точек остаётся в штрихе после передискретизации.")]
        [SerializeField] private int resampleCount = 64;
        [SerializeField] private float squareSize = 250f;
        [SerializeField] private float boundedRotation = 30f;
        [SerializeField] private float invariantRotation = 45f;
        [SerializeField] private float angleTolerance = 2f;

        private DollarOneRecognizer recognizer;

        private void Awake()
        {
            recognizer = new DollarOneRecognizer(resampleCount, squareSize, boundedRotation, invariantRotation, angleTolerance);
            RuneTemplateLibrary.RegisterAll(recognizer);
        }

        public RuneRecognitionResult Recognize(IReadOnlyList<Vector2> screenPoints)
        {
            return recognizer.Recognize(screenPoints);
        }
    }
}
