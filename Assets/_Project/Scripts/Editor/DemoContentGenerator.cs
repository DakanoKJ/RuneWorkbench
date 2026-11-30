using System.Collections.Generic;
using RuneWorkbench.Core;
using RuneWorkbench.Core.Data;
using RuneWorkbench.Debugging;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RuneWorkbench.Editor
{
    /// <summary>
    /// Собирает отладочный стенд одним пунктом меню: пробные ингредиенты,
    /// руны, рецепты и плоская сцена, в которой игровой цикл запускается
    /// мышью. Руны здесь синтетические — настоящие записываются окном
    /// RuneRecorder, но для проверки логики этого достаточно.
    /// </summary>
    public static class DemoContentGenerator
    {
        public const string DataRoot = "Assets/_Project/Data";
        private const string ScenePath = "Assets/_Project/Scenes/Debug_Workbench.unity";

        public const string BalancePath = DataRoot + "/GameBalance.asset";

        public static readonly string[] IngredientPaths =
        {
            DataRoot + "/Ingredients/glow_mushroom.asset",
            DataRoot + "/Ingredients/mana_crystal.asset",
            DataRoot + "/Ingredients/phoenix_feather.asset",
            DataRoot + "/Ingredients/newt_eye.asset"
        };

        public static readonly string[] RunePaths =
        {
            DataRoot + "/Runes/sowilo.asset",
            DataRoot + "/Runes/kenaz.asset",
            DataRoot + "/Runes/thurisaz.asset"
        };

        public static readonly string[] RecipePaths =
        {
            DataRoot + "/Recipes/amulet.asset",
            DataRoot + "/Recipes/torch.asset",
            DataRoot + "/Recipes/ward.asset"
        };

        [MenuItem("Rune Workbench/Создать отладочный стенд")]
        public static void Generate()
        {
            CreateAssets();
            CreateScene();

            Debug.Log("Отладочный стенд собран: " + ScenePath);
        }

        /// <summary>Создаёт пробные ассеты, если их ещё нет. Нужен и отладочному стенду, и MR-сцене.</summary>
        public static void CreateAssets()
        {
            GameBalanceData balance = GetOrCreate<GameBalanceData>(BalancePath);
            balance.startingCurrency = 30;
            balance.startingReputation = 3;
            balance.reputationLossPerFailure = 1;
            balance.finalCraftCurrencyThreshold = 100;
            balance.ordersPerTier = 3;
            balance.pauseBetweenOrders = 2f;
            EditorUtility.SetDirty(balance);

            // Цены подобраны так, чтобы любой заказ окупался, но ошибка
            // стоила ощутимо: потраченное на проваленный крафт не вернуть.
            // Модели пера и гриба увеличены (1.5x и 1.45x), чтобы их было удобнее брать и видно на столе.
            IngredientData mushroom = Ingredient(IngredientPaths[0], "glow_mushroom", "Светящийся гриб",
                IngredientRarity.Common, 2, "GlowMushroom", 1.45f);
            IngredientData crystal = Ingredient(IngredientPaths[1], "mana_crystal", "Кристалл маны",
                IngredientRarity.Rare, 5, "ManaCrystal", 1.0f);
            IngredientData feather = Ingredient(IngredientPaths[2], "phoenix_feather", "Перо феникса",
                IngredientRarity.Uncommon, 4, "PhoenixFeather", 1.5f);
            IngredientData eye = Ingredient(IngredientPaths[3], "newt_eye", "Глаз тритона",
                IngredientRarity.Common, 2, "NewtEye", 1.0f);

            RuneData circle = Rune(RunePaths[0], "sowilo", "Соулу", Circle(60f));
            RuneData corner = Rune(RunePaths[1], "kenaz", "Кеназ", Corner(70f));
            RuneData triangle = Rune(RunePaths[2], "thurisaz", "Турисаз", Triangle(80f));

            Recipe(RecipePaths[0], "amulet", "Амулет света", circle, 0, 90f, 15,
                Need(mushroom, 2), Need(crystal, 1));
            Recipe(RecipePaths[1], "torch", "Вечный факел", corner, 0, 75f, 20,
                Need(eye, 2), Need(feather, 1));
            Recipe(RecipePaths[2], "ward", "Оберег странника", triangle, 1, 60f, 35,
                Need(crystal, 2), Need(feather, 1), Need(mushroom, 1));

            AssetDatabase.SaveAssets();
        }

        /// <summary>
        /// Ассеты загружаются по путям уже после создания сцены: смена сцены
        /// выгружает всё, что ни в ком не удерживается, и ссылки на только что
        /// созданные объекты к моменту записи в сцену оказались бы мертвы —
        /// сцена сохранила бы пустые поля.
        /// </summary>
        private static void CreateScene()
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

            GameBalanceData balance = AssetDatabase.LoadAssetAtPath<GameBalanceData>(BalancePath);
            RecipeData[] recipes = LoadAll<RecipeData>(RecipePaths);
            RuneData[] runes = LoadAll<RuneData>(RunePaths);
            IngredientData[] palette = LoadAll<IngredientData>(IngredientPaths);

            GameObject root = new GameObject("Game");
            GameSession session = root.AddComponent<GameSession>();
            WorkbenchDebugHud hud = root.AddComponent<WorkbenchDebugHud>();

            SerializedObject sessionObject = new SerializedObject(session);
            sessionObject.FindProperty("balance").objectReferenceValue = balance;
            FillArray(sessionObject.FindProperty("recipes"), recipes);
            FillArray(sessionObject.FindProperty("runes"), runes);
            sessionObject.FindProperty("useFixedSeed").boolValue = true;
            sessionObject.ApplyModifiedPropertiesWithoutUndo();

            SerializedObject hudObject = new SerializedObject(hud);
            FillArray(hudObject.FindProperty("palette"), palette);
            hudObject.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);
        }

        public static T[] LoadAll<T>(string[] paths) where T : Object
        {
            T[] result = new T[paths.Length];
            for (int i = 0; i < paths.Length; i++)
            {
                result[i] = AssetDatabase.LoadAssetAtPath<T>(paths[i]);
                if (result[i] == null)
                {
                    Debug.LogError("Не найден ассет: " + paths[i]);
                }
            }

            return result;
        }

        public static void FillArray<T>(SerializedProperty property, T[] values) where T : Object
        {
            property.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++)
            {
                property.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
            }
        }

        /// <summary>
        /// Модель подключается по имени из Blender (ING_{model}.fbx); если её
        /// нет, ингредиент остаётся кубиком.
        /// </summary>
        private static IngredientData Ingredient(string path, string id, string displayName, IngredientRarity rarity,
            int price, string model, float visualScale = 1f)
        {
            IngredientData ingredient = GetOrCreate<IngredientData>(path);
            ingredient.id = id;
            ingredient.displayName = displayName;
            ingredient.rarity = rarity;
            ingredient.price = price;
            ingredient.visualScale = visualScale;
            ingredient.prefab = IngredientArt.GetOrCreatePrefab(model);
            EditorUtility.SetDirty(ingredient);
            return ingredient;
        }

        private static RuneData Rune(string path, string id, string displayName, List<Vector2> stroke)
        {
            RuneData rune = GetOrCreate<RuneData>(path);
            rune.id = id;
            rune.displayName = displayName;
            rune.recognitionThreshold = 0.82f;
            rune.rotationInvariant = true;
            rune.strokePoints.Clear();
            rune.strokePoints.AddRange(stroke);
            EditorUtility.SetDirty(rune);
            return rune;
        }

        private static void Recipe(string path, string id, string displayName, RuneData rune, int tier,
            float timeLimit, int reward, params IngredientRequirement[] requirements)
        {
            RecipeData recipe = GetOrCreate<RecipeData>(path);
            recipe.id = id;
            recipe.displayName = displayName;
            recipe.requiredRune = rune;
            recipe.difficultyTier = tier;
            recipe.timeLimitSeconds = timeLimit;
            recipe.currencyReward = reward;
            recipe.ingredients.Clear();
            recipe.ingredients.AddRange(requirements);
            EditorUtility.SetDirty(recipe);
        }

        private static IngredientRequirement Need(IngredientData ingredient, int count)
        {
            return new IngredientRequirement { ingredient = ingredient, count = count };
        }

        /// <summary>Переиспользует ассет, если он уже есть, чтобы повторный запуск не плодил дубликаты.</summary>
        private static T GetOrCreate<T>(string path) where T : ScriptableObject
        {
            T existing = AssetDatabase.LoadAssetAtPath<T>(path);
            if (existing != null)
            {
                return existing;
            }

            T asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        private static List<Vector2> Circle(float radius, int points = 60)
        {
            List<Vector2> result = new List<Vector2>(points);
            for (int i = 0; i < points; i++)
            {
                float angle = 2f * Mathf.PI * i / (points - 1);
                result.Add(new Vector2(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius));
            }

            return result;
        }

        private static List<Vector2> Corner(float size)
        {
            List<Vector2> result = Segment(Vector2.zero, new Vector2(0f, -size));
            result.AddRange(Segment(new Vector2(0f, -size), new Vector2(size, -size)));
            return result;
        }

        private static List<Vector2> Triangle(float size)
        {
            Vector2 a = Vector2.zero;
            Vector2 b = new Vector2(size, 0f);
            Vector2 c = new Vector2(size * 0.5f, size);

            List<Vector2> result = Segment(a, b);
            result.AddRange(Segment(b, c));
            result.AddRange(Segment(c, a));
            return result;
        }

        private static List<Vector2> Segment(Vector2 from, Vector2 to, int points = 25)
        {
            List<Vector2> result = new List<Vector2>(points);
            for (int i = 0; i < points; i++)
            {
                result.Add(Vector2.Lerp(from, to, i / (float)(points - 1)));
            }

            return result;
        }
    }
}
