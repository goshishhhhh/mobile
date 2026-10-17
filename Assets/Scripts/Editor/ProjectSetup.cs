using System;
using System.Linq;
using UnityEditor;
using UnityEditor.Android;
using UnityEditor.Build;
using UnityEditor.XR.ARCore;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Mothlight.EditorTools
{
    public static class ProjectSetup
    {
        public const string ProductName = "Mothlight";
        public const string CompanyName = "Mothlight";
        public const string PackageName = "com.mothlight.game";
        public const string Version = "1.0.0";
        private const int VersionCode = 1;

        private const int DesiredMinApiLevel = 26;
        private const int InputHandlingBoth = 2;

        private const string IconFullPath = "Assets/UI/Icon/AppIcon.png";
        private const string IconForegroundPath = "Assets/UI/Icon/AppIconForeground.png";
        private const string IconBackgroundPath = "Assets/UI/Icon/AppIconBackground.png";
        private const int IconMaxTextureSize = 2048;

        [MenuItem("Mothlight/Apply Project Settings")]
        public static void Apply()
        {
            PlayerSettings.productName = ProductName;
            PlayerSettings.companyName = CompanyName;
            PlayerSettings.bundleVersion = Version;
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, PackageName);
            PlayerSettings.Android.bundleVersionCode = VersionCode;

            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
            PlayerSettings.Android.optimizedFramePacing = true;

            int lowestSupported = Enum.GetValues(typeof(AndroidSdkVersions)).Cast<int>().Where(v => v > 0).Min();
            PlayerSettings.Android.minSdkVersion = (AndroidSdkVersions)Math.Max(DesiredMinApiLevel, lowestSupported);

            ARCoreSettings arCore = ARCoreSettings.GetOrCreateSettings();
            arCore.requirement = ARCoreSettings.Requirement.Optional;
            arCore.depth = ARCoreSettings.Requirement.Optional;
            EditorUtility.SetDirty(arCore);

            SetInputHandlingBoth();
            ApplyIcon();

            AssetDatabase.SaveAssets();
            Debug.Log($"[ProjectSetup] {ProductName} {Version} ({PackageName}), Min API {(int)PlayerSettings.Android.minSdkVersion}, IL2CPP, ARM64, ARCore Optional.");
        }

        private static void SetInputHandlingBoth()
        {
            var playerSettings = new SerializedObject(Unsupported.GetSerializedAssetInterfaceSingleton("PlayerSettings"));
            SerializedProperty handler = playerSettings.FindProperty("activeInputHandler");
            if (handler != null && handler.intValue != InputHandlingBoth)
            {
                handler.intValue = InputHandlingBoth;
                playerSettings.ApplyModifiedPropertiesWithoutUndo();
                Debug.Log("[ProjectSetup] Обработка ввода: Both. Изменение вступит в силу после перезапуска редактора.");
            }
        }

        private static void ApplyIcon()
        {
            Texture2D full = LoadIconTexture(IconFullPath);
            Texture2D foreground = LoadIconTexture(IconForegroundPath);
            Texture2D background = LoadIconTexture(IconBackgroundPath);
            if (full == null || foreground == null || background == null)
            {
                Debug.LogWarning("[ProjectSetup] Иконки не найдены в Assets/UI/Icon.");
                return;
            }

            PlatformIcon[] adaptive = PlayerSettings.GetPlatformIcons(NamedBuildTarget.Android, AndroidPlatformIconKind.Adaptive);
            foreach (PlatformIcon icon in adaptive)
            {
                icon.SetTexture(background, 0);
                icon.SetTexture(foreground, 1);
            }

            PlayerSettings.SetPlatformIcons(NamedBuildTarget.Android, AndroidPlatformIconKind.Adaptive, adaptive);

            PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { full }, IconKind.Any);
        }

        private static Texture2D LoadIconTexture(string path)
        {
            if (AssetImporter.GetAtPath(path) is TextureImporter importer
                && (importer.mipmapEnabled || importer.textureCompression != TextureImporterCompression.Uncompressed
                    || importer.maxTextureSize < IconMaxTextureSize || importer.npotScale != TextureImporterNPOTScale.None))
            {
                importer.mipmapEnabled = false;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.maxTextureSize = IconMaxTextureSize;
                importer.npotScale = TextureImporterNPOTScale.None;
                importer.alphaIsTransparency = true;
                importer.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }
    }
}
