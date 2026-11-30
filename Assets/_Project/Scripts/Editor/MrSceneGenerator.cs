using System.Collections.Generic;
using Meta.XR.MRUtilityKit;
using RuneWorkbench.Core;
using RuneWorkbench.Core.Data;
using RuneWorkbench.MR;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RuneWorkbench.Editor
{
    /// <summary>
    /// Собирает MR-сцену: passthrough и руки, MRUK, настройку верстака,
    /// лавку ингредиентов, черчение рун и игровую сессию.
    /// </summary>
    public static class MrSceneGenerator
    {
        private const string ScenePath = "Assets/_Project/Scenes/MR_Sandbox.unity";
        private const string RigPrefabPath = "Packages/com.meta.xr.sdk.core/Prefabs/OVRCameraRig.prefab";
        private const string HandPrefabPath = "Packages/com.meta.xr.sdk.core/Prefabs/OVRHandPrefab.prefab";
        private const string InteractionRigPath =
            "Packages/com.meta.xr.sdk.interaction.ovr/Runtime/Prefabs/OVRComprehensiveInteractionRig.prefab";
        private const string TmpEssentialsPath = "Packages/com.unity.ugui/Package Resources/TMP Essential Resources.unitypackage";
        private const string TmpSettingsPath = "Assets/TextMesh Pro/Resources/TMP Settings.asset";
        private const string TmpUrpShaderPath = "Assets/TextMesh Pro/Shaders/TMP_SDF-URP Unlit.shadergraph";
        private const string TextMaterialFolder = "Assets/_Project/Art/Materials";
        private const string TextMaterialPath = TextMaterialFolder + "/Text_URP.mat";
        private const string IngredientMaterialPath = TextMaterialFolder + "/Ingredient.mat";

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

            EnsureTextMeshProResources();
            WarnAboutFastPlayMode();

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            CreateLight();

            GameObject rig = (GameObject)PrefabUtility.InstantiatePrefab(rigPrefab);
            rig.name = "OVRCameraRig";

            ConfigurePassthrough(rig);
            GameObject leftHand = AttachHand(rig, "TrackingSpace/LeftHandAnchor", handPrefab, HandLeft, "LeftHand");
            GameObject rightHand = AttachHand(rig, "TrackingSpace/RightHandAnchor", handPrefab, HandRight, "RightHand");
            CreateInteractionRig(rig, leftHand, rightHand);

            DemoContentGenerator.CreateAssets();
            CreateMruk();
            CreateGameplay(leftHand, rightHand, rig.transform.Find("TrackingSpace/CenterEyeAnchor"));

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
        /// Риг Meta Interaction SDK: готовые HandGrabInteractor на обеих руках.
        /// Внутри префаба уже настроены источники данных и интерокторы, нужно
        /// только сказать ему, какой OVRCameraRig использовать в этой сцене.
        /// </summary>
        private static void CreateInteractionRig(GameObject rig, GameObject leftHand, GameObject rightHand)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(InteractionRigPath);
            if (prefab == null)
            {
                Debug.LogError("Не найден риг Interaction SDK — предметы на верстаке не будут хвататься: " +
                               InteractionRigPath);
                return;
            }

            // Риг интеракций крепится к OVRCameraRig
            GameObject interactionRig = (GameObject)PrefabUtility.InstantiatePrefab(prefab, rig.transform);
            interactionRig.name = "InteractionRig";
            interactionRig.transform.localPosition = Vector3.zero;
            interactionRig.transform.localRotation = Quaternion.identity;

            // Распаковываем префаб полностью, чтобы удаление локомоции сохранилось в сцене и APK-билде!
            PrefabUtility.UnpackPrefabInstance(interactionRig, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);

            Component cameraRigRef = FindComponent(interactionRig, "OVRCameraRigRef");
            if (cameraRigRef != null)
            {
                SerializedObject reference = new SerializedObject(cameraRigRef);
                SetReference(reference, "_ovrCameraRig", FindComponent(rig, "OVRCameraRig"));
                if (leftHand != null)
                {
                    SetReference(reference, "_leftHand", FindComponent(leftHand, "OVRHand"));
                }
                if (rightHand != null)
                {
                    SetReference(reference, "_rightHand", FindComponent(rightHand, "OVRHand"));
                }
                reference.ApplyModifiedPropertiesWithoutUndo();
            }
            else
            {
                Debug.LogWarning("В риге Interaction SDK не найден OVRCameraRigRef — проверьте захват вручную");
            }

            // Полностью уничтожаем все объекты локомоции, телепорта и перемещения:
            // В MR за физическим столом любое перемещение рига камерой
            // (от микрожестов щипка или джойстика) сдвигает виртуальный верстак относительно комнаты!
            List<GameObject> toDestroy = new List<GameObject>();
            foreach (Transform child in interactionRig.GetComponentsInChildren<Transform>(true))
            {
                if (child == null) continue;
                string n = child.name;
                if (n == "Locomotor" || n.Contains("Locomotion") || n.Contains("Teleport") ||
                    n.Contains("Turning") || n.Contains("Moving") || n.Contains("PlayerController") ||
                    n.Contains("CharacterController"))
                {
                    toDestroy.Add(child.gameObject);
                }
            }

            for (int i = 0; i < toDestroy.Count; i++)
            {
                if (toDestroy[i] != null)
                {
                    Object.DestroyImmediate(toDestroy[i]);
                }
            }

            // Отключаем дублирующие визуальные компоненты на руках OVRCameraRig:
            // OVRHandPrefab рисует примитивные серые руки через OVRMeshRenderer,
            // а Interaction SDK рисует официальные полупрозрачные руки Meta Quest (OculusHand.mat).
            DisableDuplicateVisuals(leftHand);
            DisableDuplicateVisuals(rightHand);
        }

        private static void DisableDuplicateVisuals(GameObject hand)
        {
            if (hand == null)
            {
                return;
            }

            Component skeletonRenderer = FindComponent(hand, "OVRSkeletonRenderer");
            if (skeletonRenderer != null && skeletonRenderer is MonoBehaviour mbSkel)
            {
                mbSkel.enabled = false;
            }

            Component mesh = FindComponent(hand, "OVRMesh");
            if (mesh != null && mesh is MonoBehaviour mbMesh)
            {
                mbMesh.enabled = false;
            }

            Component meshRenderer = FindComponent(hand, "OVRMeshRenderer");
            if (meshRenderer != null && meshRenderer is MonoBehaviour mbMeshRend)
            {
                mbMeshRend.enabled = false;
            }

            SkinnedMeshRenderer skinnedMeshRenderer = hand.GetComponent<SkinnedMeshRenderer>();
            if (skinnedMeshRenderer != null)
            {
                skinnedMeshRenderer.enabled = false;
            }
        }

        /// <summary>
        /// MRUK грузит комнату с устройства при старте. Стол из неё только
        /// предлагается игроку — через Link комната может и не прийти, тогда
        /// игрок размечает стол рукой.
        ///
        /// EnableWorldLock отключён: в настольном MR физический стол неподвижен,
        /// и Meta Quest имеет стабильный 6DoF-трекинг пространства. Сдвиг
        /// TrackingSpace алгоритмом WorldLock приводит к скачкам виртуального верстака.
        /// </summary>
        private static void CreateMruk()
        {
            GameObject mrukObject = new GameObject("MRUK");
            MRUK mruk = mrukObject.AddComponent<MRUK>();
            mruk.EnableWorldLock = false;
        }

        /// <summary>
        /// Игровая часть: сессия и мост к ней, рабочая зона и её настройка,
        /// лавка, купленное на верстаке и черчение руны пальцем.
        /// </summary>
        private static void CreateGameplay(GameObject leftHand, GameObject rightHand, Transform head)
        {
            GameBalanceData balance = AssetDatabase.LoadAssetAtPath<GameBalanceData>(DemoContentGenerator.BalancePath);
            RecipeData[] recipes = DemoContentGenerator.LoadAll<RecipeData>(DemoContentGenerator.RecipePaths);
            RuneData[] runes = DemoContentGenerator.LoadAll<RuneData>(DemoContentGenerator.RunePaths);
            IngredientData[] ingredients = DemoContentGenerator.LoadAll<IngredientData>(DemoContentGenerator.IngredientPaths);

            GameObject mrRoot = new GameObject("MR");
            RoomSurfaces surfaces = mrRoot.AddComponent<RoomSurfaces>();
            HandTips tips = mrRoot.AddComponent<HandTips>();
            WorkbenchItems items = mrRoot.AddComponent<WorkbenchItems>();
            TableStrokeInput strokeInput = mrRoot.AddComponent<TableStrokeInput>();
            WorkbenchVfx vfx = mrRoot.AddComponent<WorkbenchVfx>();
            WorkbenchAudio audio = mrRoot.AddComponent<WorkbenchAudio>();

            WorkbenchArea area = CreateWorkbenchArea(mrRoot);

            GameObject gameRoot = new GameObject("Game");
            GameSession session = gameRoot.AddComponent<GameSession>();
            MrGameBridge bridge = gameRoot.AddComponent<MrGameBridge>();

            LineRenderer trail = CreateLine(mrRoot, "StrokeTrail", 0.004f, new Color(0.45f, 0.85f, 1f));

            SerializedObject tipsObject = new SerializedObject(tips);
            SetReference(tipsObject, "leftHand", FindComponent(leftHand, "OVRHand"));
            SetReference(tipsObject, "rightHand", FindComponent(rightHand, "OVRHand"));
            SetReference(tipsObject, "leftSkeleton", FindComponent(leftHand, "OVRSkeleton"));
            SetReference(tipsObject, "rightSkeleton", FindComponent(rightHand, "OVRSkeleton"));
            tipsObject.ApplyModifiedPropertiesWithoutUndo();

            SerializedObject itemsObject = new SerializedObject(items);
            SetReference(itemsObject, "area", area);
            SetReference(itemsObject, "bridge", bridge);
            SetReference(itemsObject, "labelMaterial", GetStereoTextMaterial());
            SetReference(itemsObject, "fallbackMaterial", GetIngredientMaterial());
            itemsObject.ApplyModifiedPropertiesWithoutUndo();

            WorkbenchSetup setup = CreateWorkbenchSetup(mrRoot, surfaces, tips, area, session, head, strokeInput);

            SerializedObject strokeObject = new SerializedObject(strokeInput);
            SetReference(strokeObject, "area", area);
            SetReference(strokeObject, "hands", tips);
            SetReference(strokeObject, "bridge", bridge);
            SetReference(strokeObject, "trail", trail);
            SetReference(strokeObject, "vfx", vfx);
            SetReference(strokeObject, "audio", audio);
            SetReference(strokeObject, "setup", setup);
            strokeObject.ApplyModifiedPropertiesWithoutUndo();

            SerializedObject vfxObject = new SerializedObject(vfx);
            SetReference(vfxObject, "particleMaterial", GetIngredientMaterial());
            vfxObject.ApplyModifiedPropertiesWithoutUndo();

            // Сессия ждёт, пока игрок определит верстак: заказ с таймером
            // не должен тикать, пока размечается стол.
            SerializedObject sessionObject = new SerializedObject(session);
            SetReference(sessionObject, "balance", balance);
            DemoContentGenerator.FillArray(sessionObject.FindProperty("recipes"), recipes);
            DemoContentGenerator.FillArray(sessionObject.FindProperty("runes"), runes);
            SetBool(sessionObject, "beginOnStart", false);
            sessionObject.ApplyModifiedPropertiesWithoutUndo();

            SerializedObject bridgeObject = new SerializedObject(bridge);
            SetReference(bridgeObject, "strokeInput", strokeInput);
            SetReference(bridgeObject, "area", area);
            SetReference(bridgeObject, "vfx", vfx);
            SetReference(bridgeObject, "audio", audio);
            SetReference(bridgeObject, "textMaterial", GetStereoTextMaterial());
            SetReference(bridgeObject, "artifactMaterial", GetIngredientMaterial());
            bridgeObject.ApplyModifiedPropertiesWithoutUndo();

            CreateShop(mrRoot, session, bridge, area, tips, ingredients);
            DeliveryPortal portal = CreateDeliveryPortal(mrRoot, session, area, audio, vfx);
            CreateOrderBoard(mrRoot, session, bridge, area, tips, portal);

            EditorMrSimulator simulator = mrRoot.AddComponent<EditorMrSimulator>();
            SerializedObject simObject = new SerializedObject(simulator);
            SetReference(simObject, "hands", tips);
            SetReference(simObject, "setup", setup);
            SetReference(simObject, "head", head);
            SetReference(simObject, "area", area);
            SetReference(simObject, "strokeInput", strokeInput);
            simObject.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>Рабочая зона с контуром; до разметки она пустая и невидимая.</summary>
        private static WorkbenchArea CreateWorkbenchArea(GameObject parent)
        {
            LineRenderer outline = CreateLine(parent, "WorkbenchArea", 0.003f, new Color(1f, 0.8f, 0.35f));
            WorkbenchArea area = outline.gameObject.AddComponent<WorkbenchArea>();

            SerializedObject areaObject = new SerializedObject(area);
            SetReference(areaObject, "outline", outline);
            areaObject.ApplyModifiedPropertiesWithoutUndo();

            return area;
        }

        /// <summary>
        /// Сценарий настройки верстака: подсказка перед глазами, кнопки
        /// выбора стола из MRUK, отметки углов при ручной разметке.
        /// </summary>
        private static WorkbenchSetup CreateWorkbenchSetup(GameObject parent, RoomSurfaces surfaces, HandTips tips,
            WorkbenchArea area, GameSession session, Transform head, TableStrokeInput strokeInput)
        {
            GameObject setupObject = new GameObject("WorkbenchSetup");
            setupObject.transform.SetParent(parent.transform, false);
            WorkbenchSetup setup = setupObject.AddComponent<WorkbenchSetup>();

            TextMeshPro prompt = CreateText(setupObject, "Prompt", 0.2f, new Vector2(0.45f, 0.15f),
                new Vector3(0f, 1.4f, 0.6f));

            Color accept = new Color(0.45f, 0.85f, 0.5f);
            Color manual = new Color(0.4f, 0.7f, 1f);
            FingerButton acceptButton = CreateFingerButton(setupObject, "AcceptTableButton", "Да", accept, tips);
            FingerButton manualButton = CreateFingerButton(setupObject, "MarkManuallyButton", "Разметить\nсамому", manual, tips);
            FingerButton remarkButton = CreateFingerButton(setupObject, "RemarkButton", "Переставить\nстол",
                new Color(1f, 0.6f, 0.3f), tips, 2.0f, requirePinch: true);

            Color marker = new Color(1f, 0.8f, 0.35f);
            Transform firstCorner = CreateSphere(setupObject, "FirstCornerMarker", 0.035f, marker).transform;
            Transform secondCorner = CreateSphere(setupObject, "SecondCornerMarker", 0.035f, marker).transform;
            Transform holdIndicator = CreateSphere(setupObject, "HoldIndicator", 0.02f, Color.white).transform;

            SerializedObject setupSerialized = new SerializedObject(setup);
            SetReference(setupSerialized, "room", surfaces);
            SetReference(setupSerialized, "hands", tips);
            SetReference(setupSerialized, "area", area);
            SetReference(setupSerialized, "session", session);
            SetReference(setupSerialized, "head", head);
            SetReference(setupSerialized, "strokeInput", strokeInput);
            SetReference(setupSerialized, "prompt", prompt);
            SetReference(setupSerialized, "acceptTableButton", acceptButton);
            SetReference(setupSerialized, "markManuallyButton", manualButton);
            SetReference(setupSerialized, "remarkButton", remarkButton);
            SetReference(setupSerialized, "firstCornerMarker", firstCorner);
            SetReference(setupSerialized, "secondCornerMarker", secondCorner);
            SetReference(setupSerialized, "holdIndicator", holdIndicator);
            setupSerialized.ApplyModifiedPropertiesWithoutUndo();

            return setup;
        }

        /// <summary>
        /// Табличка заказа над дальним краем верстака. Начало координат
        /// таблички — её нижний край по центру; всё остальное раскладывается
        /// вверх от него. Ось Z смотрит от игрока, поэтому фон чуть дальше
        /// текста (z больше), а линии чуть ближе.
        /// </summary>
        private static void CreateOrderBoard(GameObject parent, GameSession session, MrGameBridge bridge,
            WorkbenchArea area, HandTips tips, DeliveryPortal portal = null)
        {
            GameObject boardRoot = new GameObject("OrderBoard");
            boardRoot.transform.SetParent(parent.transform, false);
            OrderBoard orderBoard = boardRoot.AddComponent<OrderBoard>();

            GameObject board = new GameObject("Board");
            board.transform.SetParent(boardRoot.transform, false);

            GameObject panel = GameObject.CreatePrimitive(PrimitiveType.Quad);
            panel.name = "Panel";
            panel.transform.SetParent(board.transform, false);
            panel.transform.localPosition = new Vector3(0f, 0.17f, 0.003f);
            panel.transform.localScale = new Vector3(0.48f, 0.34f, 1f);
            Object.DestroyImmediate(panel.GetComponent<Collider>());
            panel.GetComponent<Renderer>().sharedMaterial = CreateUnlitMaterial(new Color(0.06f, 0.06f, 0.08f));

            TextMeshPro title = CreateText(board, "Title", 0.26f, new Vector2(0.44f, 0.04f), new Vector3(0f, 0.305f, 0f));

            LineRenderer timerBar = CreateLine(board, "TimerBar", 0.008f, Color.white);
            timerBar.transform.localPosition = new Vector3(0f, 0.27f, -0.001f);
            timerBar.useWorldSpace = false;
            timerBar.positionCount = 2;
            timerBar.numCapVertices = 0;

            TextMeshPro details = CreateText(board, "Details", 0.17f, new Vector2(0.3f, 0.2f), new Vector3(-0.07f, 0.15f, 0f));
            details.alignment = TextAlignmentOptions.TopLeft;

            LineRenderer runePreview = CreateLine(board, "RunePreview", 0.004f, new Color(1f, 0.8f, 0.35f));
            runePreview.transform.localPosition = new Vector3(0.15f, 0.16f, -0.001f);
            runePreview.useWorldSpace = false;

            TextMeshPro status = CreateText(board, "Status", 0.16f, new Vector2(0.44f, 0.03f), new Vector3(0f, 0.03f, 0f));

            TextMeshPro feedback = CreateText(board, "Feedback", 0.3f, new Vector2(0.5f, 0.05f), new Vector3(0f, 0.39f, 0f));
            feedback.gameObject.SetActive(false);

            FingerButton restartButton = CreateFingerButton(boardRoot, "RestartButton", "Заново",
                new Color(0.45f, 0.85f, 0.5f), tips);

            SerializedObject boardObject = new SerializedObject(orderBoard);
            SetReference(boardObject, "session", session);
            SetReference(boardObject, "bridge", bridge);
            SetReference(boardObject, "area", area);
            SetReference(boardObject, "board", board.transform);
            SetReference(boardObject, "title", title);
            SetReference(boardObject, "details", details);
            SetReference(boardObject, "status", status);
            SetReference(boardObject, "feedback", feedback);
            SetReference(boardObject, "timerBar", timerBar);
            SetReference(boardObject, "runePreview", runePreview);
            SetReference(boardObject, "restartButton", restartButton);
            if (portal != null)
            {
                SetReference(boardObject, "portal", portal);
            }
            boardObject.ApplyModifiedPropertiesWithoutUndo();

            board.SetActive(false);
        }

        /// <summary>
        /// Пространственный портал сдачи заказов: располагается слева от верстака.
        /// Содержит основание, вращающееся световое кольцо и подпись.
        /// </summary>
        private static DeliveryPortal CreateDeliveryPortal(GameObject parent, GameSession session,
            WorkbenchArea area, WorkbenchAudio audio, WorkbenchVfx vfx)
        {
            GameObject portalRoot = new GameObject("DeliveryPortal");
            portalRoot.transform.SetParent(parent.transform, false);
            DeliveryPortal portal = portalRoot.AddComponent<DeliveryPortal>();

            GameObject visual = new GameObject("Visual");
            visual.transform.SetParent(portalRoot.transform, false);

            GameObject pedestal = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            pedestal.name = "Pedestal";
            pedestal.transform.SetParent(visual.transform, false);
            pedestal.transform.localPosition = new Vector3(0f, 0.005f, 0f);
            pedestal.transform.localScale = new Vector3(0.18f, 0.01f, 0.18f);
            Object.DestroyImmediate(pedestal.GetComponent<Collider>());
            pedestal.GetComponent<Renderer>().sharedMaterial = CreateUnlitMaterial(new Color(0.08f, 0.08f, 0.12f));

            GameObject swirlObject = new GameObject("SwirlRing");
            swirlObject.transform.SetParent(visual.transform, false);
            swirlObject.transform.localPosition = new Vector3(0f, 0.12f, 0f);

            LineRenderer swirlLine = swirlObject.AddComponent<LineRenderer>();
            swirlLine.useWorldSpace = false;
            swirlLine.loop = true;
            swirlLine.startWidth = 0.008f;
            swirlLine.endWidth = 0.008f;
            swirlLine.numCapVertices = 4;
            const int segments = 24;
            swirlLine.positionCount = segments;
            float ringRadius = 0.09f;
            for (int i = 0; i < segments; i++)
            {
                float angle = (i / (float)segments) * Mathf.PI * 2f;
                swirlLine.SetPosition(i, new Vector3(Mathf.Cos(angle) * ringRadius, Mathf.Sin(angle) * ringRadius, 0f));
            }

            Shader unlitShader = Shader.Find("Universal Render Pipeline/Unlit");
            if (unlitShader != null)
            {
                Material swirlMat = new Material(unlitShader);
                swirlMat.color = new Color(0.3f, 0.85f, 1f, 0.9f);
                swirlLine.sharedMaterial = swirlMat;
            }

            GameObject coreQuad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            coreQuad.name = "PortalCore";
            coreQuad.transform.SetParent(swirlObject.transform, false);
            coreQuad.transform.localScale = new Vector3(0.14f, 0.14f, 1f);
            Object.DestroyImmediate(coreQuad.GetComponent<Collider>());
            if (unlitShader != null)
            {
                Material coreMat = new Material(unlitShader);
                coreMat.color = new Color(0.2f, 0.6f, 0.9f, 0.45f);
                coreQuad.GetComponent<Renderer>().sharedMaterial = coreMat;
            }

            TextMeshPro label = CreateText(visual, "PortalLabel", 0.16f, new Vector2(0.25f, 0.04f), new Vector3(0f, 0.25f, 0f));
            label.text = "Портал сдачи";
            label.color = new Color(0.6f, 0.9f, 1f);

            SerializedObject portalObject = new SerializedObject(portal);
            SetReference(portalObject, "session", session);
            SetReference(portalObject, "area", area);
            SetReference(portalObject, "audio", audio);
            SetReference(portalObject, "vfx", vfx);
            SetReference(portalObject, "portalVisual", visual.transform);
            SetReference(portalObject, "swirlRing", swirlObject.transform);
            SetReference(portalObject, "portalLabel", label);
            portalObject.ApplyModifiedPropertiesWithoutUndo();

            visual.SetActive(false);
            return portal;
        }

        /// <summary>
        /// Лавка: тёмная доска со списком — в каждой строке название и цена
        /// ингредиента слева и плоская кнопка «Купить» справа. Под списком
        /// возврат покупок, сверху кошелёк. Начало координат — низ доски по
        /// центру на уровне стола.
        /// </summary>
        private static void CreateShop(GameObject parent, GameSession session, MrGameBridge bridge,
            WorkbenchArea area, HandTips tips, IngredientData[] ingredients)
        {
            const float width = 0.32f;
            const float rowStep = 0.06f;
            const float returnRow = 0.05f;
            const float firstRowAboveReturn = 0.075f;

            GameObject shopRoot = new GameObject("Shop");
            shopRoot.transform.SetParent(parent.transform, false);
            IngredientShop shop = shopRoot.AddComponent<IngredientShop>();

            GameObject shelf = new GameObject("Shelf");
            shelf.transform.SetParent(shopRoot.transform, false);

            float bottomIngredientRow = returnRow + firstRowAboveReturn;
            float topRow = bottomIngredientRow + (ingredients.Length - 1) * rowStep;
            float walletHeight = topRow + 0.055f;
            float panelHeight = walletHeight + 0.03f;

            GameObject panel = GameObject.CreatePrimitive(PrimitiveType.Quad);
            panel.name = "Panel";
            panel.transform.SetParent(shelf.transform, false);
            panel.transform.localPosition = new Vector3(0f, panelHeight * 0.5f, 0.01f);
            panel.transform.localScale = new Vector3(width, panelHeight, 1f);
            Object.DestroyImmediate(panel.GetComponent<Collider>());
            panel.GetComponent<Renderer>().sharedMaterial = CreateUnlitMaterial(new Color(0.06f, 0.06f, 0.08f));

            TextMeshPro wallet = CreateText(shelf, "Wallet", 0.18f, new Vector2(width - 0.02f, 0.03f),
                new Vector3(0f, walletHeight, 0f));

            SerializedObject shopObject = new SerializedObject(shop);
            SerializedProperty slots = shopObject.FindProperty("slots");
            slots.arraySize = ingredients.Length;

            Color buy = new Color(0.2f, 0.55f, 0.3f);

            for (int i = 0; i < ingredients.Length; i++)
            {
                IngredientData ingredient = ingredients[i];
                float y = topRow - i * rowStep;

                TextMeshPro name = CreateText(shelf, "Name_" + ingredient.id, 0.16f, new Vector2(0.19f, 0.05f),
                    new Vector3(-0.055f, y, 0f));
                name.alignment = TextAlignmentOptions.Left;
                name.text = ingredient.displayName;

                FingerButton button = CreateFlatButton(shelf, "Buy_" + ingredient.id, "Купить",
                    new Vector2(0.09f, 0.035f), buy, tips);
                button.transform.localPosition = new Vector3(0.1f, y, 0f);

                SerializedProperty slot = slots.GetArrayElementAtIndex(i);
                slot.FindPropertyRelative("ingredient").objectReferenceValue = ingredient;
                slot.FindPropertyRelative("button").objectReferenceValue = button;
                slot.FindPropertyRelative("label").objectReferenceValue = name;
            }

            FingerButton returnButton = CreateFlatButton(shelf, "ReturnButton", "Вернуть покупки",
                new Vector2(0.2f, 0.035f), new Color(0.7f, 0.25f, 0.22f), tips);
            returnButton.transform.localPosition = new Vector3(0f, returnRow, 0f);

            SetReference(shopObject, "returnButton", returnButton);
            SetReference(shopObject, "session", session);
            SetReference(shopObject, "bridge", bridge);
            SetReference(shopObject, "area", area);
            SetReference(shopObject, "shelf", shelf.transform);
            SetReference(shopObject, "wallet", wallet);
            shopObject.ApplyModifiedPropertiesWithoutUndo();

            shelf.SetActive(false);
        }

        /// <summary>
        /// Плоская кнопка — цветная табличка с надписью. Нажимается в любом
        /// месте таблички: чувствительная коробка чуть шире самой кнопки и
        /// захватывает несколько сантиметров перед ней и за ней.
        /// </summary>
        private static FingerButton CreateFlatButton(GameObject parent, string name, string label, Vector2 size,
            Color color, HandTips tips)
        {
            GameObject buttonObject = new GameObject(name);
            buttonObject.transform.SetParent(parent.transform, false);

            GameObject plate = GameObject.CreatePrimitive(PrimitiveType.Cube);
            plate.name = "Visual";
            plate.transform.SetParent(buttonObject.transform, false);
            plate.transform.localScale = new Vector3(size.x, size.y, 0.008f);
            Object.DestroyImmediate(plate.GetComponent<Collider>());
            plate.GetComponent<Renderer>().sharedMaterial = CreateUnlitMaterial(color);

            // Надпись чуть перед табличкой, чтобы не тонула в ней.
            TextMeshPro text = CreateText(buttonObject, "Label", 0.17f, size, new Vector3(0f, 0f, -0.006f));
            text.text = label;

            FingerButton button = buttonObject.AddComponent<FingerButton>();
            SerializedObject buttonSerialized = new SerializedObject(button);
            SetReference(buttonSerialized, "hands", tips);
            SetReference(buttonSerialized, "visual", plate.transform);
            buttonSerialized.FindProperty("box").vector3Value = new Vector3(size.x + 0.01f, size.y + 0.01f, 0.06f);
            buttonSerialized.ApplyModifiedPropertiesWithoutUndo();

            return button;
        }

        private static Material CreateUnlitMaterial(Color color)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null)
            {
                return null;
            }

            Material material = new Material(shader);
            material.color = color;
            return material;
        }

        /// <summary>
        /// Материал кубиков-заглушек. Хранится ассетом: спавнер создаёт кубики
        /// во время игры, и Shader.Find в сборке не найдёт шейдер, который
        /// больше ничем не используется.
        /// </summary>
        private static Material GetIngredientMaterial()
        {
            Material existing = AssetDatabase.LoadAssetAtPath<Material>(IngredientMaterialPath);
            if (existing != null)
            {
                return existing;
            }

            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null)
            {
                return null;
            }

            if (!AssetDatabase.IsValidFolder(TextMaterialFolder))
            {
                AssetDatabase.CreateFolder("Assets/_Project/Art", "Materials");
            }

            Material material = new Material(shader);
            material.name = "Ingredient";
            AssetDatabase.CreateAsset(material, IngredientMaterialPath);
            return material;
        }

        /// <summary>Кнопка — шарик с подписью над ним.</summary>
        private static FingerButton CreateFingerButton(GameObject parent, string name, string label, Color color,
            HandTips tips, float holdTime = 0.35f, bool requirePinch = false)
        {
            GameObject buttonObject = new GameObject(name);
            buttonObject.transform.SetParent(parent.transform, false);

            GameObject sphere = CreateSphere(buttonObject, "Visual", 0.05f, color);
            TextMeshPro text = CreateText(buttonObject, "Label", 0.2f, new Vector2(0.15f, 0.06f), new Vector3(0f, 0.06f, 0f));
            text.text = label;

            FingerButton button = buttonObject.AddComponent<FingerButton>();
            SerializedObject buttonSerialized = new SerializedObject(button);
            SetReference(buttonSerialized, "hands", tips);
            SetReference(buttonSerialized, "visual", sphere.transform);
            buttonSerialized.FindProperty("holdTime").floatValue = holdTime;
            buttonSerialized.FindProperty("requirePinch").boolValue = requirePinch;
            buttonSerialized.ApplyModifiedPropertiesWithoutUndo();

            buttonObject.SetActive(false);
            return button;
        }

        private static GameObject CreateSphere(GameObject parent, string name, float diameter, Color color)
        {
            GameObject sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            sphere.name = name;
            sphere.transform.SetParent(parent.transform, false);
            sphere.transform.localScale = Vector3.one * diameter;

            // Коллайдеры не нужны: касания считаются по расстоянию до пальца.
            Object.DestroyImmediate(sphere.GetComponent<Collider>());

            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader != null)
            {
                Material material = new Material(shader);
                material.color = color;
                sphere.GetComponent<Renderer>().sharedMaterial = material;
            }

            return sphere;
        }

        /// <summary>
        /// Текст в пространстве. У TextMeshPro в мире высота строки примерно
        /// fontSize / 10 метров.
        ///
        /// Позицию задаёт обычный объект-держатель, а сам текст стоит в нём
        /// в нуле. У RectTransform под обычным Transform x и y хранятся в
        /// anchoredPosition, и присвоенный в редакторе localPosition в сцену
        /// не записывается: после загрузки все надписи оказывались в начале
        /// координат родителя и наезжали друг на друга.
        /// </summary>
        private static TextMeshPro CreateText(GameObject parent, string name, float fontSize, Vector2 size,
            Vector3 localPosition)
        {
            GameObject holder = new GameObject(name);
            holder.transform.SetParent(parent.transform, false);
            holder.transform.localPosition = localPosition;

            GameObject textObject = new GameObject("Text");
            textObject.transform.SetParent(holder.transform, false);

            TextMeshPro text = textObject.AddComponent<TextMeshPro>();

            Material material = GetStereoTextMaterial();
            if (material != null)
            {
                text.font = TMP_Settings.defaultFontAsset;
                text.fontSharedMaterial = material;
            }
            text.rectTransform.sizeDelta = size;
            text.fontSize = fontSize;
            text.alignment = TextAlignmentOptions.Center;
            text.textWrappingMode = TextWrappingModes.Normal;
            text.color = Color.white;
            return text;
        }

        /// <summary>
        /// Стандартный шейдер шрифта TextMeshPro написан под встроенный рендер
        /// и в URP со stereo instancing рисуется только в левом глазу. Версия
        /// на Shader Graph работает в обоих, поэтому текст получает материал
        /// шрифта с этим шейдером. Материал сохраняется ассетом — иначе он
        /// не попадёт в сборку.
        /// </summary>
        private static Material GetStereoTextMaterial()
        {
            Material existing = AssetDatabase.LoadAssetAtPath<Material>(TextMaterialPath);
            if (existing != null)
            {
                HideExtraTextLayers(existing);
                return existing;
            }

            Shader shader = AssetDatabase.LoadAssetAtPath<Shader>(TmpUrpShaderPath);
            TMP_FontAsset font = TMP_Settings.defaultFontAsset;
            if (shader == null || font == null)
            {
                Debug.LogWarning("Ресурсы TextMeshPro ещё импортируются — текст будет виден одним глазом. " +
                                 "Пересоберите MR-сцену ещё раз");
                return null;
            }

            // Свойства (атлас, масштаб градиента) берутся у материала шрифта:
            // имена у шейдеров совпадают, меняется только сам шейдер.
            Material material = new Material(font.material);
            material.name = "Text_URP";
            material.shader = shader;
            HideExtraTextLayers(material);

            if (!AssetDatabase.IsValidFolder(TextMaterialFolder))
            {
                AssetDatabase.CreateFolder("Assets/_Project/Art", "Materials");
            }

            AssetDatabase.CreateAsset(material, TextMaterialPath);
            return material;
        }

        /// <summary>
        /// Шейдер TMP для URP всегда рисует под буквами три обводки и подложку,
        /// а включены они или нет, решает только прозрачность их цвета. По
        /// умолчанию подложка и третья обводка чёрные — текст выглядит
        /// двойным. Нужны одни буквы, поэтому все эти слои прозрачные.
        /// </summary>
        private static void HideExtraTextLayers(Material material)
        {
            string[] layerColors = { "_OutlineColor1", "_OutlineColor2", "_OutlineColor3", "_UnderlayColor" };
            for (int i = 0; i < layerColors.Length; i++)
            {
                if (material.HasProperty(layerColors[i]))
                {
                    Color color = material.GetColor(layerColors[i]);
                    color.a = 0f;
                    material.SetColor(layerColors[i], color);
                }
            }

            EditorUtility.SetDirty(material);
        }

        /// <summary>
        /// Шрифт и шейдеры TextMeshPro лежат в отдельном наборе ресурсов,
        /// который Unity сама не импортирует. Без него текст не отрисуется.
        /// </summary>
        private static void EnsureTextMeshProResources()
        {
            if (AssetDatabase.LoadAssetAtPath<Object>(TmpSettingsPath) != null)
            {
                return;
            }

            AssetDatabase.ImportPackage(TmpEssentialsPath, false);
            Debug.Log("Импортированы ресурсы TextMeshPro — без них подсказки в шлеме не видны");
        }

        /// <summary>
        /// Без перезагрузки домена в Play остаются подписки удалённого рига на
        /// Application.onBeforeRender: генератор пересоздаёт сцену, старый
        /// OVRCameraRig уничтожен, а его обработчик каждый кадр падает и не
        /// даёт новому ригу обновить положение глаз.
        /// </summary>
        private static void WarnAboutFastPlayMode()
        {
            if (!EditorSettings.enterPlayModeOptionsEnabled ||
                (EditorSettings.enterPlayModeOptions & EnterPlayModeOptions.DisableDomainReload) == 0)
            {
                return;
            }

            Debug.LogWarning("Play запускается без перезагрузки домена — Meta XR SDK так не работает: после " +
                             "пересборки сцены камера застывает. Включите Project Settings → Editor → " +
                             "Enter Play Mode Settings → Reload Domain and Scene");
        }

        /// <summary>Линия в мире: след пальца или контур верстака.</summary>
        private static LineRenderer CreateLine(GameObject parent, string name, float width, Color color)
        {
            GameObject lineObject = new GameObject(name);
            lineObject.transform.SetParent(parent.transform, false);

            LineRenderer line = lineObject.AddComponent<LineRenderer>();
            line.useWorldSpace = true;
            line.positionCount = 0;
            line.startWidth = width;
            line.endWidth = width;
            line.numCapVertices = 4;

            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader != null)
            {
                Material material = new Material(shader);
                material.color = color;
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
