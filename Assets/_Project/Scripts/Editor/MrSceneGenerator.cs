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
            AttachHand(rig, "TrackingSpace/LeftHandAnchor", handPrefab, HandLeft, "LeftHand");
            AttachHand(rig, "TrackingSpace/RightHandAnchor", handPrefab, HandRight, "RightHand");
            CreateReferenceObject();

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

        private static void AttachHand(GameObject rig, string anchorPath, GameObject handPrefab, int handType, string name)
        {
            Transform anchor = rig.transform.Find(anchorPath);
            if (anchor == null)
            {
                Debug.LogWarning("Не найден анкер " + anchorPath);
                return;
            }

            GameObject hand = (GameObject)PrefabUtility.InstantiatePrefab(handPrefab, anchor);
            hand.name = name;
            hand.transform.localPosition = Vector3.zero;
            hand.transform.localRotation = Quaternion.identity;

            SetEnumField(hand, "OVRHand", "HandType", handType);
            SetEnumField(hand, "OVRSkeleton", "_skeletonType", handType);
            SetEnumField(hand, "OVRMesh", "_meshType", handType);
        }

        /// <summary>
        /// Куб на расстоянии вытянутой руки, на высоте стола — сразу видно,
        /// что трекинг живой, масштаб верный и начало координат на полу.
        /// Материал задаётся явно: примитив из кода получает материал
        /// встроенного пайплайна, который в URP не отрисуется.
        /// </summary>
        private static void CreateReferenceObject()
        {
            GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.name = "Ориентир";
            cube.transform.position = new Vector3(0f, 1.1f, 0.5f);
            cube.transform.localScale = Vector3.one * 0.15f;

            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null)
            {
                Debug.LogWarning("Не найден шейдер URP — куб может не отрисоваться");
                return;
            }

            Material material = new Material(shader);
            material.color = new Color(0.35f, 0.75f, 1f);
            cube.GetComponent<Renderer>().sharedMaterial = material;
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
