using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Networking;

namespace Mothlight.Map
{
    public class MapTileProvider : MonoBehaviour
    {
        [Tooltip("Шаблон адреса тайла: {0} - зум, {1} - x, {2} - y.")]
        [SerializeField] private string urlTemplate = "https://tile.openstreetmap.org/{0}/{1}/{2}.png";
        [Tooltip("OSM требует User-Agent, идентифицирующий приложение.")]
        [SerializeField] private string userAgent = "Mothlight/1.0 (Android AR)";
        [SerializeField] private int maxNetworkRequests = 4;
        [Tooltip("Параллельных чтений с диска (быстрые, декодируются в фоне).")]
        [SerializeField] private int maxDiskRequests = 8;
        [SerializeField] private int memoryCacheSize = 256;
        [SerializeField] private bool useDiskCache = true;
        [SerializeField] private int requestTimeoutSeconds = 10;
        [Tooltip("Сколько дней тайл на диске считается свежим.")]
        [SerializeField] private int diskCacheDays = 30;

        private const string CacheFolder = "tiles";
        private const int KeyShiftZoom = 48;
        private const int KeyShiftX = 24;

        private readonly Dictionary<long, Texture2D> memory = new();
        private readonly LinkedList<long> lru = new();
        private readonly Dictionary<long, LinkedListNode<long>> lruNodes = new();
        private readonly Dictionary<long, List<Action<Texture2D>>> pending = new();
        private readonly LinkedList<(int z, int x, int y)> queue = new();
        private readonly HashSet<UnityWebRequest> activeRequests = new();
        private int activeNetwork;
        private int activeDisk;

        public event Action<Texture2D> TextureEvicted;

        public void Request(int zoom, int x, int y, Action<Texture2D> callback)
        {
            int count = WebMercator.TileCount(zoom);
            x = ((x % count) + count) % count; // долгота 'закольцована'
            if (y < 0 || y >= count)
            {
                callback(null);
                return;
            }

            long key = MakeKey(zoom, x, y);
            if (memory.TryGetValue(key, out Texture2D cached))
            {
                Touch(key);
                callback(cached);
                return;
            }

            if (pending.TryGetValue(key, out List<Action<Texture2D>> waiters))
            {
                waiters.Add(callback);
                return;
            }

            pending[key] = new List<Action<Texture2D>> { callback };
            queue.AddFirst((zoom, x, y));
        }

        public bool TryGetCached(int zoom, int x, int y, out Texture2D texture)
        {
            texture = null;
            if (zoom < 0)
            {
                return false;
            }

            int count = WebMercator.TileCount(zoom);
            x = ((x % count) + count) % count;
            if (y < 0 || y >= count)
            {
                return false;
            }

            long key = MakeKey(zoom, x, y);
            if (memory.TryGetValue(key, out texture) && texture != null)
            {
                Touch(key);
                return true;
            }

            texture = null;
            return false;
        }

        public static long MakeKey(int zoom, int x, int y)
        {
            return ((long)zoom << KeyShiftZoom) | ((long)x << KeyShiftX) | (long)y;
        }

        private void Update()
        {
            LinkedListNode<(int z, int x, int y)> node = queue.First;
            while (node != null)
            {
                LinkedListNode<(int z, int x, int y)> next = node.Next;
                (int z, int x, int y) = node.Value;
                bool onDisk = IsFreshOnDisk(z, x, y);

                if (onDisk ? activeDisk < maxDiskRequests : activeNetwork < maxNetworkRequests)
                {
                    queue.Remove(node);
                    StartCoroutine(Load(z, x, y, onDisk));
                }

                node = next;
            }
        }

        private IEnumerator Load(int zoom, int x, int y, bool fromDisk)
        {
            if (fromDisk)
            {
                activeDisk++;
            }
            else
            {
                activeNetwork++;
            }

            long key = MakeKey(zoom, x, y);
            Texture2D texture = null;
            bool fallBackToNetwork = false;

            string url = fromDisk ? new Uri(DiskPath(zoom, x, y)).AbsoluteUri : string.Format(urlTemplate, zoom, x, y);
            using (UnityWebRequest request = UnityWebRequestTexture.GetTexture(url, true))
            {
                activeRequests.Add(request);
                try
                {
                    if (!fromDisk)
                    {
                        request.SetRequestHeader("User-Agent", userAgent);
                        request.timeout = requestTimeoutSeconds;
                    }

                    yield return request.SendWebRequest();

                    if (this == null)
                    {
                        yield break;
                    }

                    if (request.result == UnityWebRequest.Result.Success)
                    {
                        texture = DownloadHandlerTexture.GetContent(request);
                        if (texture != null && !fromDisk)
                        {
                            SaveToDisk(zoom, x, y, request.downloadHandler.data);
                        }
                        else if (texture == null && fromDisk)
                        {
                            TryDelete(DiskPath(zoom, x, y));
                            fallBackToNetwork = true;
                        }
                    }
                    else if (fromDisk)
                    {
                        TryDelete(DiskPath(zoom, x, y));
                        fallBackToNetwork = true;
                        Debug.LogWarning($"[MapTileProvider] Тайл {zoom}/{x}/{y} с диска не прочитан: {request.error}");
                    }
                    else
                    {
                        Debug.LogWarning($"[MapTileProvider] Тайл {zoom}/{x}/{y} не загружен: {request.error}");
                    }
                }
                finally
                {
                    activeRequests.Remove(request);
                }
            }

            if (fromDisk)
            {
                activeDisk--;
            }
            else
            {
                activeNetwork--;
            }

            if (fallBackToNetwork && Application.internetReachability != NetworkReachability.NotReachable)
            {
                queue.AddFirst((zoom, x, y));
                yield break;
            }

            if (texture != null)
            {
                texture.wrapMode = TextureWrapMode.Clamp;
                texture.filterMode = FilterMode.Point;
                Store(key, texture);
            }

            if (pending.Remove(key, out List<Action<Texture2D>> waiters))
            {
                foreach (Action<Texture2D> waiter in waiters)
                {
                    waiter(texture);
                }
            }
        }

        private void Store(long key, Texture2D texture)
        {
            memory[key] = texture;
            lruNodes[key] = lru.AddFirst(key);

            while (memory.Count > memoryCacheSize && lru.Last != null)
            {
                long oldest = lru.Last.Value;
                lru.RemoveLast();
                lruNodes.Remove(oldest);
                if (memory.Remove(oldest, out Texture2D evicted))
                {
                    TextureEvicted?.Invoke(evicted);
                    Destroy(evicted);
                }
            }
        }

        private void Touch(long key)
        {
            if (lruNodes.TryGetValue(key, out LinkedListNode<long> node))
            {
                lru.Remove(node);
                lru.AddFirst(node);
            }
        }

        private string DiskPath(int zoom, int x, int y)
        {
            return Path.Combine(Application.persistentDataPath, CacheFolder, zoom.ToString(), x.ToString(), y + ".png");
        }

        private bool IsFreshOnDisk(int zoom, int x, int y)
        {
            string path = DiskPath(zoom, x, y);
            if (!useDiskCache || !File.Exists(path))
            {
                return false;
            }

            bool stale = (DateTime.UtcNow - File.GetLastWriteTimeUtc(path)).TotalDays > diskCacheDays;
            return !stale || Application.internetReachability == NetworkReachability.NotReachable;
        }

        private void SaveToDisk(int zoom, int x, int y, byte[] bytes)
        {
            if (!useDiskCache || bytes == null || bytes.Length == 0)
            {
                return;
            }

            try
            {
                string path = DiskPath(zoom, x, y);
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                File.WriteAllBytes(path, bytes);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[MapTileProvider] Не удалось сохранить тайл в кэш: {e.Message}");
            }
        }

        private static void TryDelete(string path)
        {
            try
            {
                File.Delete(path);
            }
            catch (Exception)
            {
            }
        }

        private void OnDestroy()
        {
            foreach (UnityWebRequest request in activeRequests)
            {
                try
                {
                    request.Abort();
                    request.Dispose();
                }
                catch (Exception)
                {
                }
            }

            activeRequests.Clear();
            queue.Clear();
            pending.Clear();

            foreach (Texture2D texture in memory.Values)
            {
                Destroy(texture);
            }

            memory.Clear();
            lru.Clear();
            lruNodes.Clear();
        }
    }
}
