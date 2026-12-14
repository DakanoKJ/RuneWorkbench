using System.Collections.Generic;
using RuneWorkbench.Core;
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
            TestRecipesAndBalance(ref passed, ref failed);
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
            RuneData thurisaz = AssetDatabase.LoadAssetAtPath<RuneData>(DemoContentGenerator.RunePaths[2]);

            if (sowilo == null || kenaz == null || thurisaz == null)
            {
                Debug.LogError("[MR Smoke Test] Не найдены эталонные ассеты рун для теста");
                failed++;
                return;
            }

            RuneRecognizer recognizer = new RuneRecognizer(new[] { sowilo, kenaz, thurisaz });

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

            // Подаём траекторию Турисаз (треугольник)
            RuneRecognitionResult resultThurisaz = recognizer.Recognize(thurisaz.strokePoints);
            AssertCheck(resultThurisaz.IsRecognized && resultThurisaz.Rune.id == "thurisaz",
                $"Распознавание Турисаз: {resultThurisaz.Rune?.displayName} со счётом {resultThurisaz.Score:F2}",
                ref passed, ref failed);
        }

        private static void TestRecipesAndBalance(ref int passed, ref int failed)
        {
            GameBalanceData balance = AssetDatabase.LoadAssetAtPath<GameBalanceData>(DemoContentGenerator.BalancePath);
            AssertCheck(balance != null, "Ассет баланса GameBalance.asset загружен", ref passed, ref failed);

            RecipeData[] recipes = DemoContentGenerator.LoadAll<RecipeData>(DemoContentGenerator.RecipePaths);
            AssertCheck(recipes.Length == 6, $"Загружены все 6 рецептов (факт: {recipes.Length})", ref passed, ref failed);

            bool hasTier0 = false;
            bool hasTier1 = false;
            bool hasTier2 = false;

            for (int i = 0; i < recipes.Length; i++)
            {
                RecipeData recipe = recipes[i];
                if (recipe == null)
                {
                    AssertCheck(false, $"Рецепт #{i} отсутствует", ref passed, ref failed);
                    continue;
                }

                int cost = 0;
                for (int k = 0; k < recipe.ingredients.Count; k++)
                {
                    IngredientRequirement req = recipe.ingredients[k];
                    if (req.ingredient != null)
                    {
                        cost += req.ingredient.price * req.count;
                    }
                }

                bool valid = recipe.requiredRune != null && recipe.ingredients.Count > 0 && recipe.currencyReward > cost && recipe.resultPrefab != null;
                AssertCheck(valid,
                    $"Рецепт «{recipe.displayName}» (тир {recipe.difficultyTier}): себестоимость {cost}, награда {recipe.currencyReward}, руна {recipe.requiredRune?.displayName}, 3D-префаб {recipe.resultPrefab?.name}",
                    ref passed, ref failed);

                if (recipe.difficultyTier == 0) hasTier0 = true;
                if (recipe.difficultyTier == 1) hasTier1 = true;
                if (recipe.difficultyTier == 2) hasTier2 = true;
            }

            AssertCheck(hasTier0 && hasTier1 && hasTier2,
                "Представлены рецепты всех тиров сложности (0, 1 и 2)", ref passed, ref failed);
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

                GameSession session = Object.FindAnyObjectByType<GameSession>(FindObjectsInactive.Include);
                AssertCheck(session != null, "Компонент GameSession найден в сцене", ref passed, ref failed);

                MrGameBridge bridge = Object.FindAnyObjectByType<MrGameBridge>(FindObjectsInactive.Include);
                AssertCheck(bridge != null, "Компонент MrGameBridge найден в сцене", ref passed, ref failed);

                OrderBoard board = mrRoot.GetComponentInChildren<OrderBoard>(true);
                AssertCheck(board != null, "Компонент OrderBoard найден в сцене", ref passed, ref failed);

                IngredientShop shop = mrRoot.GetComponentInChildren<IngredientShop>(true);
                AssertCheck(shop != null, "Компонент IngredientShop найден в сцене", ref passed, ref failed);

                DeliveryPortal portal = mrRoot.GetComponentInChildren<DeliveryPortal>(true);
                AssertCheck(portal != null, "Компонент DeliveryPortal найден в сцене", ref passed, ref failed);

                MrControlPanel controlPanel = mrRoot.GetComponentInChildren<MrControlPanel>(true);
                AssertCheck(controlPanel != null, "Компонент MrControlPanel (Пауза/Звук/Переставить/Выход) найден в сцене", ref passed, ref failed);
                if (controlPanel != null)
                {
                    SerializedObject sPanel = new SerializedObject(controlPanel);
                    AssertCheck(sPanel.FindProperty("pauseLabel")?.objectReferenceValue != null &&
                                sPanel.FindProperty("soundLabel")?.objectReferenceValue != null,
                        "MrControlPanel.pauseLabel и soundLabel корректно привязаны к TMP_Text", ref passed, ref failed);
                }

                QuestPerformanceOptimizer perfOpt = mrRoot.GetComponent<QuestPerformanceOptimizer>();
                AssertCheck(perfOpt != null, "Компонент QuestPerformanceOptimizer (FFR + 90Hz) подключён на MR", ref passed, ref failed);

                Material portalMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Art/Materials/Portal_BlueVortex.mat");
                AssertCheck(portalMat != null && portalMat.shader != null && portalMat.shader.name == "RuneWorkbench/BlueVortexPortal",
                    "Материал Portal_BlueVortex.mat подключён к шейдеру RuneWorkbench/BlueVortexPortal", ref passed, ref failed);

                Material dropletMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Art/Materials/Portal_Droplets.mat");
                AssertCheck(dropletMat != null, "Материал Portal_Droplets.mat (архив капель) доступен", ref passed, ref failed);

                Material coinMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Art/Materials/M_GoldCoin.mat");
                AssertCheck(coinMat != null, "Материал M_GoldCoin.mat (3D золотые монеты из портала) создан", ref passed, ref failed);

                if (portal != null)
                {
                    SerializedObject sPortal = new SerializedObject(portal);
                    ParticleSystem coinPs = sPortal.FindProperty("deliverySplash")?.objectReferenceValue as ParticleSystem;
                    ParticleSystemRenderer coinRend = coinPs != null ? coinPs.GetComponent<ParticleSystemRenderer>() : null;
                    AssertCheck(coinRend != null && coinRend.renderMode == ParticleSystemRenderMode.Mesh && coinRend.mesh != null,
                        $"PortalCoinSplash использует 3D-меш золотой монеты ({coinRend?.mesh?.name ?? "null"})", ref passed, ref failed);
                    AssertCheck(coinPs != null && coinPs.collision.enabled && coinPs.collision.radiusScale <= 0.05f,
                        $"PortalCoinSplash настроен с корректным радиусом коллизии 3D-монеты (radiusScale={coinPs?.collision.radiusScale:F3})",
                        ref passed, ref failed);
                }

                LeftHandSettingsMenu settingsMenu = mrRoot.GetComponentInChildren<LeftHandSettingsMenu>(true);
                AssertCheck(settingsMenu != null, "Компонент LeftHandSettingsMenu (меню настроек левой руки + ползунки) найден в сцене", ref passed, ref failed);

                RuneTutorialGuide tutorialGuide = mrRoot.GetComponentInChildren<RuneTutorialGuide>(true);
                AssertCheck(tutorialGuide != null, "Компонент RuneTutorialGuide (обучающая голограмма рун) найден в сцене", ref passed, ref failed);

                WindowDragHandle[] handles = mrRoot.GetComponentsInChildren<WindowDragHandle>(true);
                AssertCheck(handles != null && handles.Length >= 3,
                    $"Деревянные ручки перетаскивания окон (WindowDragHandle) подключены ({handles?.Length ?? 0} шт.)", ref passed, ref failed);

                Texture2D appIcon = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/_Project/Art/UI/AppIcon_RuneWorkbench.png");
                AssertCheck(appIcon != null, "Иконка приложения AppIcon_RuneWorkbench.png (512x512) загружена", ref passed, ref failed);

                string pkgId = PlayerSettings.GetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.Android);
                AssertCheck(pkgId == "com.RuneWorkbench.MR", $"Android Package ID настроен корректно ({pkgId})", ref passed, ref failed);

                Material runicMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Art/Materials/Workbench_RunicMat.mat");
                AssertCheck(runicMat != null && runicMat.shader != null && runicMat.shader.name == "RuneWorkbench/RunicWorkbenchMat",
                    "Материал Workbench_RunicMat.mat подключён к шейдеру RuneWorkbench/RunicWorkbenchMat", ref passed, ref failed);

                WorkbenchItems items = mrRoot.GetComponentInChildren<WorkbenchItems>(true);
                AssertCheck(items != null, "Компонент WorkbenchItems найден в сцене", ref passed, ref failed);

                WorkbenchVfx vfx = mrRoot.GetComponentInChildren<WorkbenchVfx>(true);
                AssertCheck(vfx != null, "Компонент WorkbenchVfx найден в сцене", ref passed, ref failed);
                if (vfx != null)
                {
                    SerializedObject sVfx = new SerializedObject(vfx);
                    AssertCheck(sVfx.FindProperty("sparkTexture")?.objectReferenceValue != null &&
                                sVfx.FindProperty("burstTexture")?.objectReferenceValue != null,
                        "WorkbenchVfx подключён к CC0-спрайтам частиц", ref passed, ref failed);
                }

                WorkbenchAudio audio = mrRoot.GetComponentInChildren<WorkbenchAudio>(true);
                AssertCheck(audio != null, "Компонент WorkbenchAudio найден в сцене", ref passed, ref failed);
                if (audio != null)
                {
                    SerializedObject sAudio = new SerializedObject(audio);
                    AssertCheck(sAudio.FindProperty("successClip")?.objectReferenceValue != null &&
                                sAudio.FindProperty("musicClip")?.objectReferenceValue != null,
                        "WorkbenchAudio подключён к CC0 SFX и фоновой музыке", ref passed, ref failed);
                }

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
