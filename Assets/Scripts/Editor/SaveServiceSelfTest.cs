using System.IO;
using Mothlight.Core;
using UnityEditor;
using UnityEngine;

namespace Mothlight.EditorTools
{
    public static class SaveServiceSelfTest
    {
        private const string TestFileName = "progress_selftest.json";
        private const string CreatureA = "test_a";
        private const string CreatureB = "test_b";
        private const int TestLanternLevel = 3;
        private const string CorruptJson = "{ это не json";

        [MenuItem("Mothlight/Test Save Service")]
        public static void Run()
        {
            string path = Path.Combine(Application.persistentDataPath, TestFileName);
            Cleanup(path);

            try
            {
                SaveService first = Create();
                first.AddCatch(CreatureA);
                first.AddCatch(CreatureA);
                first.AddCatch(CreatureB);
                first.LanternLevel = TestLanternLevel;
                Object.DestroyImmediate(first.gameObject);

                SaveService second = Create();
                bool restored = second.GetCatchCount(CreatureA) == 2
                                && second.GetCatchCount(CreatureB) == 1
                                && second.GetCatchCount("missing") == 0
                                && second.CaughtIds.Count == 2
                                && second.LanternLevel == TestLanternLevel;
                Object.DestroyImmediate(second.gameObject);

                File.WriteAllText(path, CorruptJson);
                SaveService third = Create();
                bool survivesCorruption = third.GetCatchCount(CreatureA) == 0 && File.Exists(path + ".corrupt");
                Object.DestroyImmediate(third.gameObject);

                Debug.Log($"[SaveSelfTest] Восстановление после перезапуска: {(restored ? "OK" : "FAIL")}; " +
                          $"битый файл: {(survivesCorruption ? "OK" : "FAIL")}; путь: {path}");
            }
            finally
            {
                Cleanup(path);
            }
        }

        private static SaveService Create()
        {
            var service = new GameObject("SaveSelfTest").AddComponent<SaveService>();
            var so = new SerializedObject(service);
            so.FindProperty("fileName").stringValue = TestFileName;
            so.ApplyModifiedPropertiesWithoutUndo();
            return service;
        }

        private static void Cleanup(string path)
        {
            foreach (string file in new[] { path, path + ".tmp", path + ".corrupt" })
            {
                if (File.Exists(file))
                {
                    File.Delete(file);
                }
            }
        }
    }
}
