using System.Collections;
using Mothlight.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Mothlight.Catch
{
    public class CatchFeedback : MonoBehaviour
    {
        [Header("UI")]
        [SerializeField] private Image flashImage;
        [SerializeField] private TMP_Text resultText;
        [SerializeField] private TMP_Text statusText;
        [SerializeField] private GameObject statusContainer;

        [Header("Цвета")]
        [SerializeField] private Color successColor = new(1f, 0.8f, 0.3f);
        [SerializeField] private Color missColor = new(1f, 0.25f, 0.2f);

        [Header("Тайминги")]
        [SerializeField] private float flashDuration = 0.4f;
        [Range(0f, 1f)]
        [SerializeField] private float flashPeakAlpha = 0.55f;
        [SerializeField] private float resultHoldDuration = 1.2f;
        [SerializeField] private float resultFadeDuration = 0.4f;

        [Header("Звук")]
        [SerializeField] private AudioSource audioSource;
        [Tooltip("Если клип не задан, звук синтезируется автоматически.")]
        [SerializeField] private AudioClip successClip;
        [SerializeField] private AudioClip missClip;
        [SerializeField] private float toneDuration = 0.25f;
        [Range(0f, 1f)]
        [SerializeField] private float toneVolume = 0.4f;
        [SerializeField] private Vector2 successToneHz = new(660f, 1320f);
        [SerializeField] private Vector2 missToneHz = new(330f, 160f);

        private Coroutine flashRoutine;
        private Coroutine resultRoutine;
        private AudioClip ownedSuccessClip;
        private AudioClip ownedMissClip;

        private void Awake()
        {
            SetAlpha(flashImage, 0f);
            resultText.gameObject.SetActive(false);
            HideStatus();
        }

        private void OnDestroy()
        {
            if (ownedSuccessClip != null)
            {
                Destroy(ownedSuccessClip);
                ownedSuccessClip = null;
            }

            if (ownedMissClip != null)
            {
                Destroy(ownedMissClip);
                ownedMissClip = null;
            }
        }

        public void ShowStatus(string text)
        {
            statusText.text = text;
            GameObject target = statusContainer != null ? statusContainer : statusText.gameObject;
            target.SetActive(true);
            if (target != statusText.gameObject)
            {
                statusText.gameObject.SetActive(true);
            }
        }

        public void HideStatus()
        {
            GameObject target = statusContainer != null ? statusContainer : statusText.gameObject;
            target.SetActive(false);
        }

        public void PlaySuccess(string message, bool playSound = true)
        {
            AudioService audio = playSound ? GameManager.Instance?.Audio : null;
            if (audio != null)
            {
                audio.PlayCatchSuccess();
                PlayVisuals(message, successColor);
                return;
            }

            if (playSound && successClip == null)
            {
                ownedSuccessClip = SynthTone.Create("SuccessTone", successToneHz.x, successToneHz.y, toneDuration, toneVolume);
                successClip = ownedSuccessClip;
            }

            Play(message, successColor, playSound ? successClip : null);
        }

        public void PlayMiss(string message, bool playSound = true)
        {
            AudioService audio = playSound ? GameManager.Instance?.Audio : null;
            if (audio != null)
            {
                audio.PlayCatchMiss();
                PlayVisuals(message, missColor);
                return;
            }

            if (playSound && missClip == null)
            {
                ownedMissClip = SynthTone.Create("MissTone", missToneHz.x, missToneHz.y, toneDuration, toneVolume);
                missClip = ownedMissClip;
            }

            Play(message, missColor, playSound ? missClip : null);
        }

        private void Play(string message, Color color, AudioClip clip)
        {
            if (clip != null && audioSource != null)
            {
                audioSource.PlayOneShot(clip);
            }

            PlayVisuals(message, color);
        }

        private void PlayVisuals(string message, Color color)
        {
            Restart(ref flashRoutine, Flash(color));
            Restart(ref resultRoutine, ShowResult(message, color));
        }

        private void Restart(ref Coroutine routine, IEnumerator enumerator)
        {
            if (routine != null)
            {
                StopCoroutine(routine);
            }

            routine = StartCoroutine(enumerator);
        }

        private IEnumerator Flash(Color color)
        {
            flashImage.color = new Color(color.r, color.g, color.b, flashPeakAlpha);
            yield return Fade(flashImage, flashPeakAlpha, flashDuration);
            flashRoutine = null;
        }

        private IEnumerator ShowResult(string message, Color color)
        {
            resultText.text = message;
            resultText.color = color;
            resultText.gameObject.SetActive(true);

            yield return new WaitForSeconds(resultHoldDuration);
            yield return Fade(resultText, color.a, resultFadeDuration);

            resultText.gameObject.SetActive(false);
            resultRoutine = null;
        }

        private static IEnumerator Fade(Graphic graphic, float fromAlpha, float duration)
        {
            for (float elapsed = 0f; elapsed < duration; elapsed += Time.deltaTime)
            {
                SetAlpha(graphic, Mathf.Lerp(fromAlpha, 0f, elapsed / duration));
                yield return null;
            }

            SetAlpha(graphic, 0f);
        }

        private static void SetAlpha(Graphic graphic, float alpha)
        {
            Color c = graphic.color;
            c.a = alpha;
            graphic.color = c;
        }
    }
}
