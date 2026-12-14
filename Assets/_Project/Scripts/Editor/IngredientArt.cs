using UnityEditor;
using UnityEngine;

namespace RuneWorkbench.Editor
{
    /// <summary>
    /// Превращает модель ингредиента из Blender в готовый префаб: URP-материал
    /// с запечёнными цветом и свечением, модель внутри префаба.
    ///
    /// Материалы из FBX не берутся: в нём только ссылки на текстуры по путям
    /// с машины художника, и импортёр собрал бы из них что придётся. Вместо
    /// этого материал строится явно по соглашению об именах:
    /// Models/ING_{Имя}.fbx, Textures/T_{Имя}_BaseColor.png и T_{Имя}_Emission.png.
    ///
    /// Размер и поворот модели здесь не трогаются — на верстаке её подгоняет
    /// под ячейку WorkbenchItems, так что масштаб экспорта из Blender неважен.
    /// </summary>
    public static class IngredientArt
    {
        private const string ArtRoot = "Assets/_Project/Art/Ingredients";
        private const string PrefabFolder = "Assets/_Project/Prefabs/Ingredients";

        /// <summary>Префаб ингредиента; null, если модели с таким именем нет.</summary>
        public static GameObject GetOrCreatePrefab(string modelName)
        {
            string modelPath = ArtRoot + "/Models/ING_" + modelName + ".fbx";
            ConfigureModel(modelPath);

            GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
            if (model == null)
            {
                Debug.LogWarning("Нет модели ингредиента: " + modelPath + " — на верстаке будет кубик");
                return null;
            }

            Material material = GetOrCreateMaterial(modelName);

            // Префаб пересобирается каждый раз: так правки модели или
            // материала доходят до игры без ручной чистки.
            GameObject root = new GameObject("ING_" + modelName);
            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(model, root.transform);
            instance.name = "Model";

            Renderer[] renderers = instance.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                Material[] shared = renderers[i].sharedMaterials;
                for (int m = 0; m < shared.Length; m++)
                {
                    shared[m] = material;
                }

                renderers[i].sharedMaterials = shared;
                renderers[i].shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderers[i].receiveShadows = false;
            }

            EnsureFolder(PrefabFolder);
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabFolder + "/ING_" + modelName + ".prefab");
            Object.DestroyImmediate(root);
            return prefab;
        }

        /// <summary>
        /// Импорт без собственных материалов FBX, камер и света — нужна
        /// только сетка. Оси приводятся к Unity при импорте, а не поворотом
        /// корня, чтобы модель стояла ровно без лишних трансформов.
        /// </summary>
        private static void ConfigureModel(string path)
        {
            ModelImporter importer = AssetImporter.GetAtPath(path) as ModelImporter;
            if (importer == null)
            {
                return;
            }

            bool changed = importer.materialImportMode != ModelImporterMaterialImportMode.None ||
                           !importer.bakeAxisConversion || importer.importCameras || importer.importLights ||
                           importer.importAnimation;

            if (!changed)
            {
                return;
            }

            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            importer.bakeAxisConversion = true;
            importer.importCameras = false;
            importer.importLights = false;
            importer.importAnimation = false;
            importer.SaveAndReimport();
        }

        private static Material GetOrCreateMaterial(string modelName)
        {
            string path = ArtRoot + "/M_" + modelName + ".mat";
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Lit");
                if (shader == null)
                {
                    Debug.LogError("Не найден шейдер URP Lit — материал ингредиента не создан");
                    return null;
                }

                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }

            Texture2D baseColor = LoadTexture(modelName, "BaseColor");
            Texture2D emission = LoadTexture(modelName, "Emission");

            material.SetTexture("_BaseMap", baseColor);
            material.SetColor("_BaseColor", Color.white);
            material.SetFloat("_Smoothness", 0.3f);

            // Свечение — часть стиля: грибы и кристаллы должны светиться
            // и в полутёмной комнате, где passthrough почти ничего не даёт.
            if (emission != null)
            {
                material.EnableKeyword("_EMISSION");
                material.SetTexture("_EmissionMap", emission);
                material.SetColor("_EmissionColor", Color.white);
                material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            }
            else
            {
                material.DisableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", Color.black);
            }

            EditorUtility.SetDirty(material);
            return material;
        }

        private static Texture2D LoadTexture(string modelName, string suffix)
        {
            string path = ArtRoot + "/Textures/T_" + modelName + "_" + suffix + ".png";
            TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null)
            {
                return null;
            }

            // Палитровые текстуры 512x64 не нуждаются в мипмапах: отключение мипмапов
            // убирает замыливание цветов и экономит 33% видеопамяти на Quest 3.
            if (importer.maxTextureSize != 512 || importer.mipmapEnabled)
            {
                importer.maxTextureSize = 512;
                importer.mipmapEnabled = false;
                importer.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path))
            {
                return;
            }

            int slash = path.LastIndexOf('/');
            EnsureFolder(path.Substring(0, slash));
            AssetDatabase.CreateFolder(path.Substring(0, slash), path.Substring(slash + 1));
        }
    }
}
