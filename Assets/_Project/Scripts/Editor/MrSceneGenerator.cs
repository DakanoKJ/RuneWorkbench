using Meta.XR.MRUtilityKit;
using RuneWorkbench.Core;
using RuneWorkbench.Core.Data;
using RuneWorkbench.MR;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RuneWorkbench.Editor
{
    /// <summary>
    /// Собирает минимальную MR-сцену: passthrough и руки, больше ничего.
    /// Это первая проверка связки Quest Link → Unity: если комната не видна
    /// или руки не отслеживаются, выяснить это лучше на пустой сцене, чем
    /// посреди отладки спавна ингредиентов.
    /// </summary>
    public static class MrSceneGenerator
    {
        private const string ScenePath = "Assets/_Project/Scenes/MR_Sandbox.unity";
        private const string RigPrefabPath = "Packages/com.meta.xr.sdk.core/Prefabs/OVRCameraRig.prefab";
        private const string HandPrefabPath = "Packages/com.meta.xr.sdk.core/Prefabs/OVRHandPrefab.prefab";
        private const string FallbackRoomPathFormat = "Packages/com.meta.xr.mrutilitykit/Core/Rooms/Prefabs/Office/Office{0:00}.prefab";
        private const int FallbackRoomCount = 10;

        // Значения OVRHand.Hand и OVRSkeleton.SkeletonType / OVRMesh.MeshType:
        // поля помечены internal, поэтому выставляются через SerializedObject.
        // Нумерация идёт от нуля при None = -1, а не с единицы.
        private const int HandLeft = 0;
        private const int HandRight = 1;

        // OVRManager.TrackingOrigin: EyeLevel = 0, FloorLevel = 1
        private const int TrackingOriginFloorLevel = 1;

        // OVROverlay.OverlayType: None = 0, Underlay = 1, Overlay = 2
        private const int OverlayTypeUnderlay = 1;

        [MenuItem("Rune Workbench/Создать MR-сцену")]
        public static void Generate()
        {
            GameObject rigPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(RigPrefabPath);
            GameObject handPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(HandPrefabPath);

            if (rigPrefab == null || handPrefab == null)
            {
                Debug.LogError("Не найдены префабы Meta XR Core — проверьте, что пакет установлен");
                return;
            }

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            CreateLight();

            GameObject rig = (GameObject)PrefabUtility.InstantiatePrefab(rigPrefab);
            rig.name = "OVRCameraRig";

            ConfigurePassthrough(rig);
            GameObject leftHand = AttachHand(rig, "TrackingSpace/LeftHandAnchor", handPrefab, HandLeft, "LeftHand");
            GameObject rightHand = AttachHand(rig, "TrackingSpace/RightHandAnchor", handPrefab, HandRight, "RightHand");

            DemoContentGenerator.CreateAssets();
            CreateMruk();
            CreateGameplay(leftHand, rightHand);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);

            Debug.Log("MR-сцена собрана: " + ScenePath + ". Запускайте Play с подключённым Quest Link");
        }

        /// <summary>
        /// Passthrough рисуется под сценой, поэтому камере нужен прозрачный
        /// фон — иначе сплошной скайбокс перекроет видео с камер шлема.
        /// </summary>
        private static void ConfigurePassthrough(GameObject rig)
        {
            Component manager = FindComponent(rig, "OVRManager");
            if (manager != null)
            {
                SerializedObject managerObject = new SerializedObject(manager);
                SetBool(managerObject, "isInsightPassthroughEnabled", true);

                // В префабе начало координат — уровень глаз, и всё, что
                // расставлено по высоте комнаты, оказывается над головой.
                // Игре нужен пол: стол и предметы живут в координатах комнаты.
                SerializedProperty origin = managerObject.FindProperty("_trackingOriginType");
                if (origin != null)
                {
                    origin.enumValueIndex = TrackingOriginFloorLevel;
                }

                managerObject.ApplyModifiedPropertiesWithoutUndo();
            }

            System.Type layerType = FindType("OVRPassthroughLayer");
            if (layerType != null && rig.GetComponent(layerType) == null)
            {
                Component layer = rig.AddComponent(layerType);
                SerializedObject layerObject = new SerializedObject(layer);
                SerializedProperty overlayType = layerObject.FindProperty("overlayType");
                if (overlayType != null)
                {
                    overlayType.enumValueIndex = OverlayTypeUnderlay;
                }

                layerObject.ApplyModifiedPropertiesWithoutUndo();
            }

            Transform centerEye = rig.transform.Find("TrackingSpace/CenterEyeAnchor");
            if (centerEye == null)
            {
                Debug.LogWarning("В префабе рига не найден CenterEyeAnchor — фон камеры настройте вручную");
                return;
            }

            Camera camera = centerEye.GetComponent<Camera>();
            if (camera != null)
            {
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = new Color(0f, 0f, 0f, 0f);
            }
        }

        private static GameObject AttachHand(GameObject rig, string anchorPath, GameObject handPrefab, int handType, string name)
        {
            Transform anchor = rig.transform.Find(anchorPath);
            if (anchor == null)
            {
                Debug.LogWarning("Не найден анкер " + anchorPath);
                return null;
            }

            GameObject hand = (GameObject)PrefabUtility.InstantiatePrefab(handPrefab, anchor);
            hand.name = name;
            hand.transform.localPosition = Vector3.zero;
            hand.transform.localRotation = Quaternion.identity;

            SetEnumField(hand, "OVRHand", "HandType", handType);
            SetEnumField(hand, "OVRSkeleton", "_skeletonType", handType);
            SetEnumField(hand, "OVRMesh", "_meshType", handType);

            return hand;
        }

        /// <summary>
        /// MRUK грузит комнату с устройства при старте. Запасные комнаты
        /// в Editor подставляет EditorRoomFallback, если через Link комната
        /// не пришла; на шлеме они не используются.
        /// </summary>
        private static void CreateMruk()
        {
            GameObject mrukObject = new GameObject("MRUK");
            MRUK mruk = mrukObject.AddComponent<MRUK>();
            if (mruk.SceneSettings == null)
            {
                mruk.SceneSettings = new MRUK.MRUKSettings();
            }

            mruk.SceneSettings.RoomPrefabs = LoadFallbackRooms();
            mrukObject.AddComponent<EditorRoomFallback>();
        }

        /// <summary>
        /// Офисы из комплекта MRUK: в каждом есть стол, а без стола верстак
        /// и черчение руны проверить нельзя.
        /// </summary>
        private static GameObject[] LoadFallbackRooms()
        {
            System.Collections.Generic.List<GameObject> rooms = new System.Collections.Generic.List<GameObject>();
            for (int i = 0; i < FallbackRoomCount; i++)
            {
                string path = string.Format(FallbackRoomPathFormat, i);
                GameObject room = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (room != null)
                {
                    rooms.Add(room);
                }
            }

            if (rooms.Count == 0)
            {
                Debug.LogWarning("Не найдены комнаты-префабы MRUK — запасной комнаты в Editor не будет");
            }

            return rooms.ToArray();
        }

        /// <summary>
        /// Игровая часть: сессия и мост к ней, спавн ингредиентов по комнате
        /// и черчение руны пальцем по столешнице.
        /// </summary>
        private static void CreateGameplay(GameObject leftHand, GameObject rightHand)
        {
            GameBalanceData balance = AssetDatabase.LoadAssetAtPath<GameBalanceData>(DemoContentGenerator.BalancePath);
            RecipeData[] recipes = DemoContentGenerator.LoadAll<RecipeData>(DemoContentGenerator.RecipePaths);
            RuneData[] runes = DemoContentGenerator.LoadAll<RuneData>(DemoContentGenerator.RunePaths);
            IngredientData[] ingredients = DemoContentGenerator.LoadAll<IngredientData>(DemoContentGenerator.IngredientPaths);

            GameObject mrRoot = new GameObject("MR");
            RoomSurfaces surfaces = mrRoot.AddComponent<RoomSurfaces>();
            HandTips tips = mrRoot.AddComponent<HandTips>();
            IngredientSpawner spawner = mrRoot.AddComponent<IngredientSpawner>();
            TableStrokeInput strokeInput = mrRoot.AddComponent<TableStrokeInput>();

            GameObject gameRoot = new GameObject("Game");
            GameSession session = gameRoot.AddComponent<GameSession>();
            MrGameBridge bridge = gameRoot.AddComponent<MrGameBridge>();

            LineRenderer trail = CreateTrail(mrRoot);

            SerializedObject tipsObject = new SerializedObject(tips);
            SetReference(tipsObject, "leftHand", FindComponent(leftHand, "OVRHand"));
            SetReference(tipsObject, "rightHand", FindComponent(rightHand, "OVRHand"));
            SetReference(tipsObject, "leftSkeleton", FindComponent(leftHand, "OVRSkeleton"));
            SetReference(tipsObject, "rightSkeleton", FindComponent(rightHand, "OVRSkeleton"));
            tipsObject.ApplyModifiedPropertiesWithoutUndo();

            SerializedObject spawnerObject = new SerializedObject(spawner);
            SetReference(spawnerObject, "room", surfaces);
            SetReference(spawnerObject, "hands", tips);
            DemoContentGenerator.FillArray(spawnerObject.FindProperty("catalogue"), ingredients);
            spawnerObject.ApplyModifiedPropertiesWithoutUndo();

            SerializedObject strokeObject = new SerializedObject(strokeInput);
            SetReference(strokeObject, "room", surfaces);
            SetReference(strokeObject, "hands", tips);
            SetReference(strokeObject, "trail", trail);
            strokeObject.ApplyModifiedPropertiesWithoutUndo();

            SerializedObject sessionObject = new SerializedObject(session);
            SetReference(sessionObject, "balance", balance);
            DemoContentGenerator.FillArray(sessionObject.FindProperty("recipes"), recipes);
            DemoContentGenerator.FillArray(sessionObject.FindProperty("runes"), runes);
            sessionObject.ApplyModifiedPropertiesWithoutUndo();

            SerializedObject bridgeObject = new SerializedObject(bridge);
            SetReference(bridgeObject, "spawner", spawner);
            SetReference(bridgeObject, "strokeInput", strokeInput);
            bridgeObject.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>След за пальцем: без него не видно, что именно начерчено на столе.</summary>
        private static LineRenderer CreateTrail(GameObject parent)
        {
            GameObject trailObject = new GameObject("StrokeTrail");
            trailObject.transform.SetParent(parent.transform, false);

            LineRenderer line = trailObject.AddComponent<LineRenderer>();
            line.useWorldSpace = true;
            line.positionCount = 0;
            line.startWidth = 0.004f;
            line.endWidth = 0.004f;
            line.numCapVertices = 4;

            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader != null)
            {
                Material material = new Material(shader);
                material.color = new Color(0.45f, 0.85f, 1f);
                line.sharedMaterial = material;
            }

            return line;
        }

        private static void SetReference(SerializedObject serialized, string fieldName, Object value)
        {
            SerializedProperty property = serialized.FindProperty(fieldName);
            if (property == null)
            {
                Debug.LogWarning("Не найдено поле " + fieldName);
                return;
            }

            property.objectReferenceValue = value;
        }

        private static void CreateLight()
        {
            GameObject lightObject = new GameObject("Directional Light");
            Light light = lightObject.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1f;
            lightObject.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
        }

        private static void SetEnumField(GameObject target, string componentName, string fieldName, int value)
        {
            Component component = FindComponent(target, componentName);
            if (component == null)
            {
                return;
            }

            SerializedObject serialized = new SerializedObject(component);
            SerializedProperty property = serialized.FindProperty(fieldName);
            if (property == null)
            {
                Debug.LogWarning(componentName + " не имеет поля " + fieldName + " — задайте сторону руки вручную");
                return;
            }

            property.intValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetBool(SerializedObject serialized, string fieldName, bool value)
        {
            SerializedProperty property = serialized.FindProperty(fieldName);
            if (property != null)
            {
                property.boolValue = value;
            }
        }

        /// <summary>
        /// Компоненты Meta ищутся по имени типа, чтобы генератор не тянул
        /// жёсткую ссылку на сборку SDK и не ломал компиляцию, если пакет
        /// переименует или переместит класс.
        /// </summary>
        private static Component FindComponent(GameObject target, string typeName)
        {
            Component[] components = target.GetComponentsInChildren<Component>(true);
            for (int i = 0; i < components.Length; i++)
            {
                if (components[i] != null && components[i].GetType().Name == typeName)
                {
                    return components[i];
                }
            }

            return null;
        }

        private static System.Type FindType(string typeName)
        {
            System.Reflection.Assembly[] assemblies = System.AppDomain.CurrentDomain.GetAssemblies();
            for (int i = 0; i < assemblies.Length; i++)
            {
                System.Type type = assemblies[i].GetType(typeName);
                if (type != null)
                {
                    return type;
                }
            }

            Debug.LogWarning("Не найден тип " + typeName);
            return null;
        }
    }
}
