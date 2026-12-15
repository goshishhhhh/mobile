using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Mothlight.Core
{
    public class SaveService : MonoBehaviour
    {
        private const string TempSuffix = ".tmp";
        private const string CorruptSuffix = ".corrupt";
        private const string ConsumedSeparator = "|";
        private const int TrailSaveBatch = 12;

        [SerializeField] private string fileName = "progress.json";
        [SerializeField] private bool prettyPrint = true;

        private ProgressData data;
        private bool isDirty;
        private int trailUnsaved;

        public string FilePath => Path.Combine(Application.persistentDataPath, fileName);

        private ProgressData Data => data ??= Load();

        public IReadOnlyList<string> CaughtIds
        {
            get
            {
                var ids = new List<string>();
                foreach (CatchRecord record in Data.catches)
                {
                    if (record.count > 0)
                    {
                        ids.Add(record.creatureId);
                    }
                }

                return ids;
            }
        }

        public int LanternLevel
        {
            get => Data.lanternLevel;
            set
            {
                Data.lanternLevel = value;
                Save();
            }
        }

        public int LanternXp => Data.lanternXp;

        public void SetLantern(int level, int xp)
        {
            Data.lanternLevel = level;
            Data.lanternXp = xp;
            Save();
        }

        public bool IsSpawnConsumed(string spawnKey)
        {
            string suffix = ConsumedSeparator + spawnKey;
            return Data.consumedSpawns.Exists(entry => entry.EndsWith(suffix));
        }

        public void ConsumeSpawn(string spawnKey, long window, long oldestWindowToKeep)
        {
            Data.consumedSpawns.RemoveAll(entry => ParseWindow(entry) < oldestWindowToKeep);
            if (!IsSpawnConsumed(spawnKey))
            {
                Data.consumedSpawns.Add(window + ConsumedSeparator + spawnKey);
            }

            Save();
        }

        private static long ParseWindow(string entry)
        {
            int separator = entry.IndexOf(ConsumedSeparator, StringComparison.Ordinal);
            return separator > 0 && long.TryParse(entry[..separator], out long window) ? window : long.MinValue;
        }

        public float StoredCharge => Data.lanternCharge;

        public long ChargeStamp => Data.chargeStampUtc;

        public void SetCharge(float charge, long stampUtcTicks)
        {
            Data.lanternCharge = charge;
            Data.chargeStampUtc = stampUtcTicks;
            Save();
        }

        public IReadOnlyList<TrailPoint> Trail => Data.trail;

        public void AddTrailPoint(double latitude, double longitude, int maxPoints)
        {
            Data.trail.Add(new TrailPoint { lat = latitude, lon = longitude });
            if (Data.trail.Count > maxPoints)
            {
                Data.trail.RemoveRange(0, Data.trail.Count - maxPoints);
            }

            isDirty = true;
            trailUnsaved++;
            if (trailUnsaved >= TrailSaveBatch)
            {
                Save();
            }
        }

        public int GetCatchCount(string creatureId)
        {
            CatchRecord record = FindRecord(creatureId);
            return record?.count ?? 0;
        }

        public int AddCatch(string creatureId)
        {
            CatchRecord record = FindRecord(creatureId);
            if (record == null)
            {
                record = new CatchRecord { creatureId = creatureId };
                Data.catches.Add(record);
            }

            record.count++;
            // Пишем сразу: Android может убить приложение без OnApplicationQuit
            Save();
            return record.count;
        }

        public void Save()
        {
            isDirty = true;
            trailUnsaved = 0;
            string json = JsonUtility.ToJson(Data, prettyPrint);
            string tempPath = FilePath + TempSuffix;

            try
            {
                File.WriteAllText(tempPath, json);
                if (File.Exists(FilePath))
                {
                    File.Delete(FilePath);
                }

                File.Move(tempPath, FilePath);
                isDirty = false;
            }
            catch (Exception e)
            {
                Debug.LogError($"[SaveService] Не удалось сохранить прогресс: {e.Message}");
            }
        }

        [ContextMenu("Сбросить прогресс")]
        public void ResetProgress()
        {
            data = new ProgressData();
            Save();
            Debug.Log("[SaveService] Прогресс сброшен.");
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused && isDirty)
            {
                Save();
            }
        }

        private void OnApplicationQuit()
        {
            if (isDirty)
            {
                Save();
            }
        }

        private CatchRecord FindRecord(string creatureId)
        {
            foreach (CatchRecord record in Data.catches)
            {
                if (record.creatureId == creatureId)
                {
                    return record;
                }
            }

            return null;
        }

        private ProgressData Load()
        {
            string path = FilePath;
            string tempPath = path + TempSuffix;

            if (!File.Exists(path) && File.Exists(tempPath))
            {
                try
                {
                    File.Move(tempPath, path);
                }
                catch (Exception e)
                {
                    Debug.LogWarning($"[SaveService] Не удалось восстановить временный файл: {e.Message}");
                }
            }

            if (!File.Exists(path))
            {
                return new ProgressData();
            }

            try
            {
                var loaded = JsonUtility.FromJson<ProgressData>(File.ReadAllText(path));
                if (loaded == null)
                {
                    throw new InvalidDataException("пустой файл");
                }

                loaded.catches ??= new List<CatchRecord>();
                loaded.catches.RemoveAll(c => c == null || string.IsNullOrEmpty(c.creatureId));
                loaded.consumedSpawns ??= new List<string>();
                loaded.consumedSpawns.RemoveAll(string.IsNullOrEmpty);
                loaded.trail ??= new List<TrailPoint>();
                loaded.trail.RemoveAll(t => t == null);
                if (float.IsNaN(loaded.lanternCharge) || float.IsInfinity(loaded.lanternCharge) || loaded.lanternCharge < 0f)
                {
                    loaded.lanternCharge = 0f;
                }

                if (loaded.chargeStampUtc < 0L || loaded.chargeStampUtc > DateTime.MaxValue.Ticks)
                {
                    loaded.chargeStampUtc = 0L;
                }

                loaded.version = ProgressData.CurrentVersion;
                Debug.Log($"[SaveService] Загружен прогресс: {loaded.catches.Count} видов, файл {path}");
                return loaded;
            }
            catch (Exception e)
            {
                Debug.LogError($"[SaveService] Файл сохранения повреждён ({e.Message}), начинаем заново.");
                try
                {
                    File.Copy(path, path + CorruptSuffix, true);
                }
                catch (Exception copyEx)
                {
                    Debug.LogWarning($"[SaveService] Не удалось сохранить копию битого файла: {copyEx.Message}");
                }

                return new ProgressData();
            }
        }
    }
}
