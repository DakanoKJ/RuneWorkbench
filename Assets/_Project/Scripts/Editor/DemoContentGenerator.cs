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
            DataRoot + "/Recipes/ward.asset",
            DataRoot + "/Recipes/elixir.asset",
            DataRoot + "/Recipes/lantern.asset",
            DataRoot + "/Recipes/crown.asset"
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
            balance.ordersPerTier = 2;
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
            Recipe(RecipePaths[3], "elixir", "Эликсир прозрения", circle, 1, 65f, 30,
                Need(eye, 2), Need(mushroom, 2), Need(crystal, 1));
            Recipe(RecipePaths[4], "lantern", "Фонарь феникса", corner, 1, 60f, 32,
                Need(feather, 2), Need(mushroom, 1), Need(crystal, 1));
            Recipe(RecipePaths[5], "crown", "Венец рун", triangle, 2, 55f, 50,
                Need(crystal, 2), Need(feather, 2), Need(eye, 1), Need(mushroom, 1));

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
            recipe.resultPrefab = GetOrCreateArtifactPrefab(id);
            recipe.ingredients.Clear();
            recipe.ingredients.AddRange(requirements);
            EditorUtility.SetDirty(recipe);
        }

        private static GameObject GetOrCreateArtifactPrefab(string recipeId)
        {
            const string artRoot = "Assets/_Project/Art/Artifacts";
            const string prefabFolder = "Assets/_Project/Prefabs/Artifacts";
            string modelPath = artRoot + "/ART_" + recipeId + ".fbx";

            ModelImporter importer = AssetImporter.GetAtPath(modelPath) as ModelImporter;
            if (importer != null)
            {
                bool needsReimport = importer.materialImportMode != ModelImporterMaterialImportMode.None ||
                                     !importer.bakeAxisConversion || importer.importCameras ||
                                     importer.importLights || importer.importAnimation;
                if (needsReimport)
                {
                    importer.materialImportMode = ModelImporterMaterialImportMode.None;
                    importer.bakeAxisConversion = true;
                    importer.importCameras = false;
                    importer.importLights = false;
                    importer.importAnimation = false;
                    importer.SaveAndReimport();
                }
            }

            GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
            if (model == null)
            {
                return null;
            }

            Material artifactMat = GetOrCreateArtifactMaterial(artRoot, recipeId);
            if (artifactMat == null)
            {
                Material metalMat = GetOrCreateTrimMaterial(artRoot, "Metal");
                Material propsMat = GetOrCreateTrimMaterial(artRoot, "Props");
                Material furnitureMat = GetOrCreateTrimMaterial(artRoot, "Furniture");
                artifactMat = recipeId == "elixir" ? propsMat : (recipeId == "ward" ? furnitureMat : metalMat);
            }

            GameObject root = new GameObject("ART_" + recipeId);
            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(model, root.transform);
            instance.name = "Model";

            Renderer[] renderers = instance.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                Material[] shared = renderers[i].sharedMaterials;
                for (int m = 0; m < shared.Length; m++)
                {
                    shared[m] = artifactMat;
                }

                renderers[i].sharedMaterials = shared;
                renderers[i].shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderers[i].receiveShadows = false;
            }

            if (!AssetDatabase.IsValidFolder(prefabFolder))
            {
                AssetDatabase.CreateFolder("Assets/_Project/Prefabs", "Artifacts");
            }

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, prefabFolder + "/ART_" + recipeId + ".prefab");
            Object.DestroyImmediate(root);
            return prefab;
        }

        private static Material GetOrCreateArtifactMaterial(string artRoot, string recipeId)
        {
            Texture2D baseTex = LoadArtifactTexture(artRoot + "/Textures/T_ART_" + recipeId + "_BaseColor.png", isNormal: false);
            if (baseTex == null)
            {
                return null;
            }

            Texture2D emisTex = LoadArtifactTexture(artRoot + "/Textures/T_ART_" + recipeId + "_Emission.png", isNormal: false);
            string matPath = artRoot + "/M_ART_" + recipeId + ".mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null)
            {
                return mat;
            }

            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, matPath);
            }
            else
            {
                mat.shader = shader;
            }

            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", baseTex);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.35f);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0.08f);

            if (emisTex != null && mat.HasProperty("_EmissionMap"))
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetTexture("_EmissionMap", emisTex);
                mat.SetColor("_EmissionColor", Color.white * 1.15f);
            }
            else
            {
                mat.DisableKeyword("_EMISSION");
            }

            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material GetOrCreateTrimMaterial(string artRoot, string trimName)
        {
            string matPath = artRoot + "/M_Trim_" + trimName + ".mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null)
            {
                return mat;
            }

            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, matPath);
            }
            else
            {
                mat.shader = shader;
            }

            Texture2D baseTex = LoadArtifactTexture(artRoot + "/Textures/T_Trim_" + trimName + "_BaseColor.png", isNormal: false);
            Texture2D normalTex = LoadArtifactTexture(artRoot + "/Textures/T_Trim_" + trimName + "_Normal.png", isNormal: true);

            if (baseTex != null && mat.HasProperty("_BaseMap"))
            {
                mat.SetTexture("_BaseMap", baseTex);
            }
            if (mat.HasProperty("_BaseColor"))
            {
                Color tint = trimName == "Metal" ? new Color(1f, 0.86f, 0.58f) : Color.white;
                mat.SetColor("_BaseColor", tint);
            }
            if (normalTex != null && mat.HasProperty("_BumpMap"))
            {
                mat.SetTexture("_BumpMap", normalTex);
                mat.EnableKeyword("_NORMALMAP");
            }
            if (mat.HasProperty("_Smoothness"))
            {
                mat.SetFloat("_Smoothness", trimName == "Metal" ? 0.6f : 0.35f);
            }
            if (mat.HasProperty("_Metallic"))
            {
                mat.SetFloat("_Metallic", trimName == "Metal" ? 0.4f : 0.05f);
            }
            if (mat.HasProperty("_EmissionColor"))
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", new Color(0.32f, 0.22f, 0.08f));
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            }

            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Texture2D LoadArtifactTexture(string path, bool isNormal)
        {
            TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer != null)
            {
                bool desiredMip = isNormal;
                bool changed = importer.maxTextureSize != 512 ||
                               importer.mipmapEnabled != desiredMip ||
                               (isNormal && importer.textureType != TextureImporterType.NormalMap);
                if (changed)
                {
                    importer.maxTextureSize = 512;
                    importer.mipmapEnabled = desiredMip;
                    if (isNormal)
                    {
                        importer.textureType = TextureImporterType.NormalMap;
                    }
                    importer.SaveAndReimport();
                }
            }

            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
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
