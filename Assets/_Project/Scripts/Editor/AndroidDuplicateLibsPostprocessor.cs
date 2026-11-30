using System.IO;
using UnityEditor.Android;
using UnityEngine;

namespace RuneWorkbench.Editor
{
    /// <summary>
    /// Разрешает конфликт дублирования libopenxr_loader.so между com.unity.xr.openxr (openxr_loader.aar)
    /// и Meta XR Core SDK (OVRPlugin.aar) при сборке APK для Meta Quest.
    /// </summary>
    public class AndroidDuplicateLibsPostprocessor : IPostGenerateGradleAndroidProject
    {
        public int callbackOrder => 999999;

        public void OnPostGenerateGradleAndroidProject(string path)
        {
            Debug.Log($"[AndroidDuplicateLibsPostprocessor] Проверка Gradle-проекта: {path}");

            // path обычно указывает на unityLibrary или корень проекта Gradle
            string rootDir = Directory.Exists(Path.Combine(path, "launcher"))
                ? path
                : Directory.GetParent(path)?.FullName;

            if (string.IsNullOrEmpty(rootDir))
            {
                Debug.LogWarning("[AndroidDuplicateLibsPostprocessor] Не удалось определить корень Gradle-проекта из: " + path);
                return;
            }

            PatchGradleFile(Path.Combine(rootDir, "launcher", "build.gradle"));
            PatchGradleFile(Path.Combine(rootDir, "unityLibrary", "build.gradle"));
        }

        public static void PatchGradleFile(string filePath)
        {
            if (!File.Exists(filePath)) return;

            string content = File.ReadAllText(filePath);
            if (content.Contains("libopenxr_loader.so"))
            {
                return;
            }

            const string pickFirstRule = "pickFirsts += ['**/libopenxr_loader.so']";

            if (content.Contains("jniLibs {"))
            {
                content = content.Replace("jniLibs {", "jniLibs {\n            " + pickFirstRule);
            }
            else if (content.Contains("packaging {"))
            {
                content = content.Replace("packaging {", "packaging {\n        jniLibs {\n            " + pickFirstRule + "\n        }");
            }
            else if (content.Contains("android {"))
            {
                content = content.Replace("android {", "android {\n    packaging {\n        jniLibs {\n            " + pickFirstRule + "\n        }\n    }");
            }
            else
            {
                return;
            }

            File.WriteAllText(filePath, content);
            Debug.Log($"[AndroidDuplicateLibsPostprocessor] Добавлено правило pickFirsts для libopenxr_loader.so в {filePath}");
        }
    }
}
