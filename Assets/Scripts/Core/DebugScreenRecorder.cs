#if UNITY_EDITOR || DEBUG
using System;
using System.Collections;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.XR.ARFoundation;

namespace Mothlight.Core
{
    public class DebugScreenRecorder : MonoBehaviour
    {
        private const int TargetWidth = 320;
        private const float CaptureIntervalSeconds = 0.65f;
        private const int MaxFramesPerSession = 120;
        private const int MaxStoredSessions = 3;
        private const int JpegQuality = 75;

        private string sessionDir;
        private string telemetryPath;
        private RenderTexture captureRT;
        private byte[] workBuffer;
        private int width;
        private int height;
        private int frameCount;
        private float startTime;
        private float lastCaptureTime;
        private bool readbackPending;
        private readonly object fileLock = new();
        private float fpsTimer;
        private int fpsFrames;
        private float latestAvgFps;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoStart()
        {
            if (!Debug.isDebugBuild || Application.isEditor || Application.isBatchMode || FindAnyObjectByType<DebugScreenRecorder>() != null)
            {
                return;
            }

            var go = new GameObject("DebugScreenRecorder");
            DontDestroyOnLoad(go);
            go.AddComponent<DebugScreenRecorder>();
        }

        private void Awake()
        {
            string root = Path.Combine(Application.persistentDataPath, "DebugCaptures");
            Directory.CreateDirectory(root);
            PruneOldSessions(root);

            sessionDir = Path.Combine(root, $"session_{DateTime.Now:yyyyMMdd_HHmmss}");
            Directory.CreateDirectory(sessionDir);
            telemetryPath = Path.Combine(sessionDir, "telemetry.txt");
            File.WriteAllText(telemetryPath, "frame,elapsedSec,scene,avgFps,frameMs,arState\n");

            startTime = Time.unscaledTime;
            lastCaptureTime = startTime - CaptureIntervalSeconds;
            Debug.Log($"[DebugRecorder] Saving frames to: {sessionDir}");
        }

        private void OnEnable()
        {
            StartCoroutine(CaptureLoop());
        }

        private void OnDestroy()
        {
            if (captureRT != null)
            {
                captureRT.Release();
                Destroy(captureRT);
                captureRT = null;
            }
        }

        private void Update()
        {
            fpsTimer += Time.unscaledDeltaTime;
            fpsFrames++;
            if (fpsTimer >= 1f)
            {
                latestAvgFps = fpsFrames / fpsTimer;
                fpsTimer = 0f;
                fpsFrames = 0;
            }
        }

        private IEnumerator CaptureLoop()
        {
            var waitEnd = new WaitForEndOfFrame();
            while (enabled)
            {
                yield return waitEnd;

                if (frameCount >= MaxFramesPerSession || readbackPending)
                {
                    continue;
                }

                float now = Time.unscaledTime;
                if (now - lastCaptureTime < CaptureIntervalSeconds)
                {
                    continue;
                }

                if (Screen.width <= 0 || Screen.height <= 0)
                {
                    continue;
                }

                EnsureRenderTexture();
                if (captureRT == null)
                {
                    continue;
                }

                lastCaptureTime = now;
                readbackPending = true;

                RenderTexture fullRT = RenderTexture.GetTemporary(Screen.width, Screen.height, 0, RenderTextureFormat.ARGB32);
                ScreenCapture.CaptureScreenshotIntoRenderTexture(fullRT);
                Graphics.Blit(fullRT, captureRT);
                RenderTexture.ReleaseTemporary(fullRT);

                int index = ++frameCount;
                float elapsed = now - startTime;
                float frameMs = Time.unscaledDeltaTime * 1000f;
                string sceneName = SceneManager.GetActiveScene().name;
                string arState = ARSession.state.ToString();
                float avgFps = latestAvgFps;

                AsyncGPUReadback.Request(captureRT, 0, TextureFormat.RGBA32, request =>
                    OnReadback(request, index, elapsed, sceneName, avgFps, frameMs, arState));
            }
        }

        private void EnsureRenderTexture()
        {
            int targetW = Mathf.Min(TargetWidth, Screen.width);
            int targetH = Mathf.Max(64, Mathf.RoundToInt((float)Screen.height * targetW / Screen.width) & ~1);
            if (captureRT != null && width == targetW && height == targetH)
            {
                return;
            }

            if (captureRT != null)
            {
                captureRT.Release();
                Destroy(captureRT);
            }

            width = targetW;
            height = targetH;
            captureRT = new RenderTexture(width, height, 0, RenderTextureFormat.ARGB32)
            {
                name = "DebugRecorderRT"
            };
            captureRT.Create();
            workBuffer = new byte[width * height * 4];
        }

        private void OnReadback(
            AsyncGPUReadbackRequest request,
            int index,
            float elapsed,
            string sceneName,
            float avgFps,
            float frameMs,
            string arState)
        {
            readbackPending = false;
            if (request.hasError || workBuffer == null)
            {
                return;
            }

            NativeArray<byte> raw = request.GetData<byte>();
            int byteCount = width * height * 4;
            if (raw.Length < byteCount || workBuffer.Length != byteCount)
            {
                return;
            }

            if (SystemInfo.graphicsUVStartsAtTop)
            {
                int rowBytes = width * 4;
                for (int y = 0; y < height; y++)
                {
                    int srcOffset = (height - 1 - y) * rowBytes;
                    int dstOffset = y * rowBytes;
                    NativeArray<byte>.Copy(raw, srcOffset, workBuffer, dstOffset, rowBytes);
                }
            }
            else
            {
                raw.CopyTo(workBuffer);
            }

            byte[] jpg = ImageConversion.EncodeArrayToJPG(
                workBuffer,
                GraphicsFormat.R8G8B8A8_UNorm,
                (uint)width,
                (uint)height,
                0,
                JpegQuality);

            string framePath = Path.Combine(sessionDir, $"frame_{index:0000}.jpg");
            string telemetryLine = string.Format(
                CultureInfo.InvariantCulture,
                "{0},{1:0.00},{2},{3:0.0},{4:0.0},{5}\n",
                index,
                elapsed,
                sceneName,
                avgFps,
                frameMs,
                arState);
            string tPath = telemetryPath;

            Task.Run(() =>
            {
                try
                {
                    File.WriteAllBytes(framePath, jpg);
                    lock (fileLock)
                    {
                        File.AppendAllText(tPath, telemetryLine);
                    }
                }
                catch (Exception e)
                {
                    Debug.LogWarning($"[DebugRecorder] Write failed: {e.Message}");
                }
            });
        }

        private static void PruneOldSessions(string root)
        {
            try
            {
                DirectoryInfo[] dirs = new DirectoryInfo(root)
                    .GetDirectories("session_*")
                    .OrderByDescending(d => d.Name)
                    .Skip(MaxStoredSessions - 1)
                    .ToArray();

                foreach (DirectoryInfo dir in dirs)
                {
                    dir.Delete(true);
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[DebugRecorder] Prune failed: {e.Message}");
            }
        }
    }
}
#endif
