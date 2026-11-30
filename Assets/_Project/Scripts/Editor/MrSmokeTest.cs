using System.Collections.Generic;
using RuneWorkbench.Core.Data;
using RuneWorkbench.Core.Runes;
using RuneWorkbench.MR;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RuneWorkbench.Editor
{
    /// <summary>
    /// Автоматизированный тест компонентов MR и игровой логики без необходимости
    /// подключения VR-шлема Meta Quest. Позволяет мгновенно проверить валидацию
    /// стола, распознавание рун и целостность собранной сцены.
    /// </summary>
    public static class MrSmokeTest
    {
        private const string MrScenePath = "Assets/_Project/Scenes/MR_Sandbox.unity";

        [MenuItem("Rune Workbench/Запустить автотест MR без шлема")]
        public static void RunAllTests()
        {
            Debug.Log("<color=cyan><b>[MR Smoke Test] Запуск автоматической проверки проекта без шлема...</b></color>");

            int passed = 0;
            int failed = 0;

            TestTableHeightValidation(ref passed, ref failed);
            TestRuneRecognizerMatching(ref passed, ref failed);
            TestSceneIntegrity(ref passed, ref failed);

            if (failed == 0)
            {
                Debug.Log($"<color=lime><b>[MR Smoke Test] ВСЕ ТЕСТЫ ПРОЙДЕНЫ УСПЕШНО ({passed} проверок)!</b></color>\n" +
                          "Проект полностью работоспособен без VR-шлема.");
            }
            else
            {
                Debug.LogError($"<color=red><b>[MR Smoke Test] ТЕСТЫ ЗАВЕРШИЛИСЬ С ОШИБКАМИ: пройдено {passed}, провалено {failed}!</b></color>");
            }
        }

        private static void TestTableHeightValidation(ref int passed, ref int failed)
        {
            GameObject testObj = new GameObject("Temp_Test_Setup");
            WorkbenchSetup setup = testObj.AddComponent<WorkbenchSetup>();
            SerializedObject sObj = new SerializedObject(setup);

            GameObject headObj = new GameObject("Temp_Head");
            headObj.transform.position = new Vector3(0f, 1.40f, 0f);
            sObj.FindProperty("head").objectReferenceValue = headObj.transform;
            sObj.ApplyModifiedPropertiesWithoutUndo();

            // Приватный метод ValidateCornerHeight вызываем через рефлексию
            var method = typeof(WorkbenchSetup).GetMethod("ValidateCornerHeight",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);

            if (method == null)
            {
                Debug.LogError("[MR Smoke Test] Метод ValidateCornerHeight не найден в WorkbenchSetup");
                failed++;
                Object.DestroyImmediate(headObj);
                Object.DestroyImmediate(testObj);
                return;
            }

            object[] argsTooLow = { new Vector3(0f, 0.20f, 0.5f), null };
            bool resTooLow = (bool)method.Invoke(setup, argsTooLow);
            AssertCheck(!resTooLow, "Угол близко к полу (0.20м) корректно отклонён", ref passed, ref failed);

            object[] argsTooHigh = { new Vector3(0f, 1.30f, 0.5f), null };
            bool resTooHigh = (bool)method.Invoke(setup, argsTooHigh);
            AssertCheck(!resTooHigh, "Угол в воздухе (1.30м) корректно отклонён", ref passed, ref failed);

            object[] argsAboveHead = { new Vector3(0f, 1.35f, 0.5f), null };
            bool resAboveHead = (bool)method.Invoke(setup, argsAboveHead);
            AssertCheck(!resAboveHead, "Угол на уровне глаз (1.35м при голове 1.40м) корректно отклонён", ref passed, ref failed);

            object[] argsDesk = { new Vector3(0f, 0.75f, 0.5f), null };
            bool resDesk = (bool)method.Invoke(setup, argsDesk);
            AssertCheck(resDesk, "Угол на высоте реального стола (0.75м) успешно принят", ref passed, ref failed);

            Object.DestroyImmediate(headObj);
            Object.DestroyImmediate(testObj);
        }

        private static void TestRuneRecognizerMatching(ref int passed, ref int failed)
        {
            RuneData sowilo = AssetDatabase.LoadAssetAtPath<RuneData>(DemoContentGenerator.RunePaths[0]);
            RuneData kenaz = AssetDatabase.LoadAssetAtPath<RuneData>(DemoContentGenerator.RunePaths[1]);

            if (sowilo == null || kenaz == null)
            {
                Debug.LogError("[MR Smoke Test] Не найдены эталонные ассеты рун для теста");
                failed++;
                return;
            }

            RuneRecognizer recognizer = new RuneRecognizer(new[] { sowilo, kenaz });

            // Подаём идеальную траекторию руны Соулу (круг)
            RuneRecognitionResult resultSowilo = recognizer.Recognize(sowilo.strokePoints);
            AssertCheck(resultSowilo.IsRecognized && resultSowilo.Rune.id == "sowilo",
                $"Распознавание Соулу: {resultSowilo.Rune?.displayName} со счётом {resultSowilo.Score:F2}",
                ref passed, ref failed);

            // Подаём траекторию Кеназ
            RuneRecognitionResult resultKenaz = recognizer.Recognize(kenaz.strokePoints);
            AssertCheck(resultKenaz.IsRecognized && resultKenaz.Rune.id == "kenaz",
                $"Распознавание Кеназ: {resultKenaz.Rune?.displayName} со счётом {resultKenaz.Score:F2}",
                ref passed, ref failed);
        }

        private static void TestSceneIntegrity(ref int passed, ref int failed)
        {
            Scene scene = EditorSceneManager.OpenScene(MrScenePath, OpenSceneMode.Single);
            AssertCheck(scene.IsValid(), $"MR-сцена {MrScenePath} корректно открыта", ref passed, ref failed);

            GameObject mrRoot = GameObject.Find("MR");
            AssertCheck(mrRoot != null, "Объект MR найден в сцене", ref passed, ref failed);

            if (mrRoot != null)
            {
                HandTips tips = mrRoot.GetComponent<HandTips>();
                AssertCheck(tips != null, "Компонент HandTips подключён", ref passed, ref failed);

                TableStrokeInput strokeInput = mrRoot.GetComponent<TableStrokeInput>();
                AssertCheck(strokeInput != null, "Компонент TableStrokeInput подключён", ref passed, ref failed);

                EditorMrSimulator simulator = mrRoot.GetComponent<EditorMrSimulator>();
                AssertCheck(simulator != null, "Компонент EditorMrSimulator подключён для игры без очков", ref passed, ref failed);

                WorkbenchSetup setup = mrRoot.GetComponentInChildren<WorkbenchSetup>(true);
                AssertCheck(setup != null, "Компонент WorkbenchSetup найден в иерархии MR", ref passed, ref failed);

                if (strokeInput != null)
                {
                    SerializedObject sStroke = new SerializedObject(strokeInput);
                    SerializedProperty pSetup = sStroke.FindProperty("setup");
                    AssertCheck(pSetup != null && pSetup.objectReferenceValue != null,
                        "TableStrokeInput.setup корректно связан с WorkbenchSetup", ref passed, ref failed);
                }
            }
        }

        private static void AssertCheck(bool condition, string description, ref int passed, ref int failed)
        {
            if (condition)
            {
                Debug.Log($"  <color=green>✓ [PASS]</color> {description}");
                passed++;
            }
            else
            {
                Debug.LogError($"  <color=red>✗ [FAIL]</color> {description}");
                failed++;
            }
        }
    }
}
