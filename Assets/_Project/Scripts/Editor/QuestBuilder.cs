using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace RuneWorkbench.Editor
{
    /// <summary>
    /// Сборка MR-сцены в APK для запуска прямо на шлеме. Через Link комната
    /// может не прийти, а руки заметно запаздывают — на устройстве нет ни
    /// того, ни другого, поэтому окончательная проверка MR-слоя идёт здесь.
    /// </summary>
    public static class QuestBuilder
    {
        private const string ScenePath = "Assets/_Project/Scenes/MR_Sandbox.unity";
        private const string OutputPath = "Builds/Quest/RuneWorkbench.apk";

        [MenuItem("Rune Workbench/Собрать APK для Quest")]
        public static void Build()
        {
            BuildApk(BuildOptions.None);
        }

        [MenuItem("Rune Workbench/Собрать и запустить на Quest")]
        public static void BuildAndRun()
        {
            // AutoRunPlayer ставит APK через adb и запускает его — шлем
            // должен быть подключён кабелем с включённым режимом разработчика.
            BuildApk(BuildOptions.AutoRunPlayer);
        }

        private static void BuildApk(BuildOptions options)
        {
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
            {
                // Переключение платформы переимпортирует ассеты — это долго,
                // поэтому без явного согласия его не запускаем.
                bool switchTarget = EditorUtility.DisplayDialog(
                    "Rune Workbench",
                    "Для сборки нужна платформа Android. Переключить? Первый раз это займёт несколько минут.",
                    "Переключить",
                    "Отмена");

                if (!switchTarget)
                {
                    return;
                }

                if (!EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android))
                {
                    Debug.LogError("Не удалось переключиться на Android — проверьте, что установлен модуль Android Build Support");
                    return;
                }
            }

            EnableFastHandTracking();

            Debug.Log("QuestBuilder: автоматическая генерация актуальной MR-сцены перед сборкой...");
            MrSceneGenerator.Generate();

            // Предварительно патчим существующие Gradle-файлы, если они есть в Library
            string beeGradlePath = Path.Combine(Application.dataPath, "..", "Library", "Bee", "Android", "Prj", "IL2CPP", "Gradle");
            if (Directory.Exists(beeGradlePath))
            {
                AndroidDuplicateLibsPostprocessor.PatchGradleFile(Path.Combine(beeGradlePath, "launcher", "build.gradle"));
                AndroidDuplicateLibsPostprocessor.PatchGradleFile(Path.Combine(beeGradlePath, "unityLibrary", "build.gradle"));
            }

            Directory.CreateDirectory(Path.GetDirectoryName(OutputPath));

            BuildPlayerOptions buildOptions = new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = OutputPath,
                target = BuildTarget.Android,
                targetGroup = BuildTargetGroup.Android,
                options = options
            };

            BuildReport report = BuildPipeline.BuildPlayer(buildOptions);
            BuildSummary summary = report.summary;

            if (summary.result == BuildResult.Succeeded)
            {
                Debug.Log("APK собран: " + Path.GetFullPath(OutputPath) +
                          " (" + (summary.totalSize / (1024 * 1024)) + " МБ)");
            }
            else
            {
                Debug.LogError("Сборка APK не удалась: " + summary.result + ", ошибок: " + summary.totalErrors);
            }
        }

        /// <summary>
        /// Режим быстрого движения рук: трекинг чаще и с меньшей задержкой.
        /// Попадает в манифест при сборке, поэтому на Link не влияет.
        /// </summary>
        private static void EnableFastHandTracking()
        {
            OVRProjectConfig config = OVRProjectConfig.CachedProjectConfig;
            if (config.handTrackingFrequency == OVRProjectConfig.HandTrackingFrequency.HIGH)
            {
                return;
            }

            config.handTrackingFrequency = OVRProjectConfig.HandTrackingFrequency.HIGH;
            OVRProjectConfig.CommitProjectConfig(config);
        }
    }
}
