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
        private const string DataRoot = "Assets/_Project/Data";
        private const string ScenePath = "Assets/_Project/Scenes/Debug_Workbench.unity";

        [MenuItem("Rune Workbench/Создать отладочный стенд")]
        public static void Generate()
        {
            GameBalanceData balance = CreateBalance();

            IngredientData herb = CreateIngredient("herb", "Трава", IngredientRarity.Common);
            IngredientData crystal = CreateIngredient("crystal", "Кристалл", IngredientRarity.Rare);
            IngredientData feather = CreateIngredient("feather", "Перо", IngredientRarity.Uncommon);
            IngredientData coal = CreateIngredient("coal", "Уголь", IngredientRarity.Common);

            RuneData circle = CreateRune("sowilo", "Соулу", Circle(60f), 0.82f);
            RuneData corner = CreateRune("kenaz", "Кеназ", Corner(70f), 0.82f);
            RuneData triangle = CreateRune("thurisaz", "Турисаз", Triangle(80f), 0.82f);

            List<RecipeData> recipes = new List<RecipeData>
            {
                CreateRecipe("amulet", "Амулет света", circle, 0, 90f, 15,
                    Need(herb, 2), Need(crystal, 1)),
                CreateRecipe("torch", "Вечный факел", corner, 0, 75f, 20,
                    Need(coal, 2), Need(feather, 1)),
                CreateRecipe("ward", "Оберег странника", triangle, 1, 60f, 35,
                    Need(crystal, 2), Need(feather, 1), Need(herb, 1))
            };

            List<RuneData> runes = new List<RuneData> { circle, corner, triangle };
            List<IngredientData> palette = new List<IngredientData> { herb, crystal, feather, coal };

            AssetDatabase.SaveAssets();
            CreateScene(balance, recipes, runes, palette);

            Debug.Log("Отладочный стенд собран: " + ScenePath);
        }

        private static void CreateScene(GameBalanceData balance, List<RecipeData> recipes,
            List<RuneData> runes, List<IngredientData> palette)
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

            GameObject root = new GameObject("Game");
            GameSession session = root.AddComponent<GameSession>();
            WorkbenchDebugHud hud = root.AddComponent<WorkbenchDebugHud>();

            SerializedObject sessionObject = new SerializedObject(session);
            sessionObject.FindProperty("balance").objectReferenceValue = balance;
            FillArray(sessionObject.FindProperty("recipes"), recipes.ToArray());
            FillArray(sessionObject.FindProperty("runes"), runes.ToArray());
            sessionObject.FindProperty("useFixedSeed").boolValue = true;
            sessionObject.ApplyModifiedPropertiesWithoutUndo();

            SerializedObject hudObject = new SerializedObject(hud);
            FillArray(hudObject.FindProperty("palette"), palette.ToArray());
            hudObject.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);
        }

        private static void FillArray<T>(SerializedProperty property, T[] values) where T : Object
        {
            property.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++)
            {
                property.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
            }
        }

        private static GameBalanceData CreateBalance()
        {
            GameBalanceData balance = CreateAsset<GameBalanceData>(DataRoot + "/GameBalance.asset");
            balance.startingReputation = 3;
            balance.reputationLossPerFailure = 1;
            balance.finalCraftCurrencyThreshold = 100;
            balance.ordersPerTier = 3;
            balance.pauseBetweenOrders = 2f;
            EditorUtility.SetDirty(balance);
            return balance;
        }

        private static IngredientData CreateIngredient(string id, string displayName, IngredientRarity rarity)
        {
            IngredientData ingredient = CreateAsset<IngredientData>(DataRoot + "/Ingredients/" + id + ".asset");
            ingredient.id = id;
            ingredient.displayName = displayName;
            ingredient.rarity = rarity;
            EditorUtility.SetDirty(ingredient);
            return ingredient;
        }

        private static RuneData CreateRune(string id, string displayName, List<Vector2> stroke, float threshold)
        {
            RuneData rune = CreateAsset<RuneData>(DataRoot + "/Runes/" + id + ".asset");
            rune.id = id;
            rune.displayName = displayName;
            rune.recognitionThreshold = threshold;
            rune.rotationInvariant = true;
            rune.strokePoints.Clear();
            rune.strokePoints.AddRange(stroke);
            EditorUtility.SetDirty(rune);
            return rune;
        }

        private static RecipeData CreateRecipe(string id, string displayName, RuneData rune, int tier,
            float timeLimit, int reward, params IngredientRequirement[] requirements)
        {
            RecipeData recipe = CreateAsset<RecipeData>(DataRoot + "/Recipes/" + id + ".asset");
            recipe.id = id;
            recipe.displayName = displayName;
            recipe.requiredRune = rune;
            recipe.difficultyTier = tier;
            recipe.timeLimitSeconds = timeLimit;
            recipe.currencyReward = reward;
            recipe.ingredients.Clear();
            recipe.ingredients.AddRange(requirements);
            EditorUtility.SetDirty(recipe);
            return recipe;
        }

        private static IngredientRequirement Need(IngredientData ingredient, int count)
        {
            return new IngredientRequirement { ingredient = ingredient, count = count };
        }

        /// <summary>Переиспользует ассет, если он уже есть, чтобы ссылки в сцене не рвались при повторном запуске.</summary>
        private static T CreateAsset<T>(string path) where T : ScriptableObject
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
