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
        private const string CustomFontTtfPath = "Assets/_Project/Art/UI/Fonts/Liber-Struct.ttf";
        private const string CustomFontAssetPath = "Assets/_Project/Art/UI/Fonts/LiberStruct_SDF.asset";
        private const string TextMaterialFolder = "Assets/_Project/Art/Materials";
        private const string TextMaterialPath = TextMaterialFolder + "/Text_URP.mat";
        private const string IngredientMaterialPath = TextMaterialFolder + "/Ingredient.mat";
        private const string BorderMaterialPath = TextMaterialFolder + "/UI_FantasyBorder.mat";
        private const string WoodMaterialPath = TextMaterialFolder + "/UI_Wood.mat";
        private const string ParchmentMaterialPath = TextMaterialFolder + "/UI_Parchment.mat";
        private const string PortalSwirlMaterialPath = TextMaterialFolder + "/Portal_Swirl.mat";
        private const string BlueVortexMaterialPath = TextMaterialFolder + "/Portal_BlueVortex.mat";
        private const string PortalDropletsMaterialPath = TextMaterialFolder + "/Portal_Droplets.mat";
        private const string GoldCoinFbxPath = "Assets/_Project/Art/VFX/VFX_GoldCoin.fbx";
        private const string GoldCoinBaseTexPath = "Assets/_Project/Art/VFX/T_GoldCoin_BaseColor.png";
        private const string GoldCoinEmisTexPath = "Assets/_Project/Art/VFX/T_GoldCoin_Emission.png";
        private const string GoldCoinMaterialPath = TextMaterialFolder + "/M_GoldCoin.mat";
        private const string TutorialGuideMaterialPath = TextMaterialFolder + "/RuneTutorialGuide.mat";
        private const string AppIconPath = "Assets/_Project/Art/UI/AppIcon_RuneWorkbench.png";
        private const string RunicMatMaterialPath = TextMaterialFolder + "/Workbench_RunicMat.mat";
        private const string StrokeCoreMaterialPath = TextMaterialFolder + "/Stroke_Core.mat";
        private const string StrokeGlowMaterialPath = TextMaterialFolder + "/Stroke_Glow.mat";
        private const string PortalSwirlTexturePath = "Assets/_Project/Art/VFX/VFX_PortalSwirl.png";
        private const string PortalDropletTexturePath = "Assets/_Project/Art/VFX/VFX_PortalDroplet.png";
        private const string WoodColorTexPath = "Assets/_Project/Art/UI/Textures/T_Wood051_Color.jpg";
        private const string WoodNormalTexPath = "Assets/_Project/Art/UI/Textures/T_Wood051_NormalGL.jpg";
        private const string PaperColorTexPath = "Assets/_Project/Art/UI/Textures/T_Paper001_Color.jpg";
        private const string PropCandlePath = "Assets/_Project/Art/Props/PROP_Candle.fbx";
        private const string PropScrollPath = "Assets/_Project/Art/Props/PROP_Scroll.fbx";
        private const string PropCoinPilePath = "Assets/_Project/Art/Props/PROP_CoinPile.fbx";
        private const string TrimPropsMaterialPath = "Assets/_Project/Art/Artifacts/M_Trim_Props.mat";
        private const string TrimMetalMaterialPath = "Assets/_Project/Art/Artifacts/M_Trim_Metal.mat";
        private const string VfxFolder = "Assets/_Project/Art/VFX";
        private const string SfxFolder = "Assets/_Project/Audio/SFX";
        private const string MusicPath = "Assets/_Project/Audio/Music/BGM_Workshop.mp3";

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
            ConfigureAppBranding();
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
            mrRoot.AddComponent<QuestPerformanceOptimizer>();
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

            LineRenderer trail = CreateAdditiveLine(mrRoot, "StrokeTrail", 0.0045f,
                StrokeCoreMaterialPath, new Color(1f, 0.86f, 0.38f, 1f));
            LineRenderer glowTrail = CreateAdditiveLine(mrRoot, "StrokeTrailGlow", 0.024f,
                StrokeGlowMaterialPath, new Color(1f, 0.36f, 0.02f, 0.52f));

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
            SetReference(strokeObject, "glowTrail", glowTrail);
            SetReference(strokeObject, "vfx", vfx);
            SetReference(strokeObject, "audio", audio);
            SetReference(strokeObject, "setup", setup);
            strokeObject.ApplyModifiedPropertiesWithoutUndo();

            ConfigureVfx(vfx, area);
            ConfigureAudio(audio);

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

            DeliveryPortal portal = CreateDeliveryPortal(mrRoot, session, area, audio, vfx);
            Transform shopShelf = CreateShop(mrRoot, session, bridge, area, tips, portal, audio, ingredients);
            Transform orderBoardTransform = CreateOrderBoard(mrRoot, session, bridge, area, tips, portal);
            CreateRuneTutorialGuide(mrRoot, session, area, strokeInput);
            LeftHandSettingsMenu settingsMenu = CreateLeftHandSettingsMenu(mrRoot, tips, head, session, setup, audio, bridge, strokeInput);
            Transform controlPanelRoot = CreateControlPanel(mrRoot, session, area, setup, audio, tips, settingsMenu);

            // Деревянные боковые ручки перетаскивания на доске заказов (вместе с верхней панелью), лавке и меню настроек!
            AttachWoodenDragHandle(orderBoardTransform, "OrderDragHandle", new Vector3(-0.332f, 0.17f, 0.011f),
                isLeftSide: true, companion: controlPanelRoot, tips, bridge, strokeInput, audio, area, head, pitchDegrees: 0f);
            AttachWoodenDragHandle(shopShelf, "ShopDragHandle", new Vector3(0.242f, 0.21f, 0.015f),
                isLeftSide: false, companion: null, tips, bridge, strokeInput, audio, area, head, pitchDegrees: -10f);
            AttachWoodenDragHandle(settingsMenu.MenuRoot, "SettingsDragHandle", new Vector3(0.238f, 0f, 0.012f),
                isLeftSide: false, companion: null, tips, bridge, strokeInput, audio, area, head, pitchDegrees: 0f);

            EditorMrSimulator simulator = mrRoot.AddComponent<EditorMrSimulator>();
            SerializedObject simObject = new SerializedObject(simulator);
            SetReference(simObject, "hands", tips);
            SetReference(simObject, "setup", setup);
            SetReference(simObject, "head", head);
            SetReference(simObject, "area", area);
            SetReference(simObject, "strokeInput", strokeInput);
            simObject.ApplyModifiedPropertiesWithoutUndo();

            // Отключаем тени на всех сгенерированных MR-объектах для максимальной производительности Quest 3
            Renderer[] allRenderers = mrRoot.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < allRenderers.Length; i++)
            {
                allRenderers[i].shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                allRenderers[i].receiveShadows = false;
            }
        }

        /// <summary>Рабочая зона с руническим алхимическим кругом и контуром; до разметки скрыта.</summary>
        private static WorkbenchArea CreateWorkbenchArea(GameObject parent)
        {
            LineRenderer outline = CreateLine(parent, "WorkbenchArea", 0.0025f, new Color(1f, 0.74f, 0.28f));
            WorkbenchArea area = outline.gameObject.AddComponent<WorkbenchArea>();

            GameObject runicMat = GameObject.CreatePrimitive(PrimitiveType.Quad);
            runicMat.name = "RunicMat";
            runicMat.transform.SetParent(outline.transform, false);
            runicMat.transform.localPosition = new Vector3(0f, 0.0015f, 0f);
            runicMat.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            Object.DestroyImmediate(runicMat.GetComponent<Collider>());

            Renderer matRenderer = runicMat.GetComponent<Renderer>();
            Material runicMaterial = GetOrCreateRunicMatMaterial();
            if (runicMaterial != null)
            {
                matRenderer.sharedMaterial = runicMaterial;
            }
            runicMat.SetActive(false);

            SerializedObject areaObject = new SerializedObject(area);
            SetReference(areaObject, "outline", outline);
            SetReference(areaObject, "runicMat", runicMat.transform);
            SetReference(areaObject, "runicMatRenderer", matRenderer);
            areaObject.ApplyModifiedPropertiesWithoutUndo();

            return area;
        }

        /// <summary>
        /// Сценарий настройки верстака: подсказка перед глазами, кнопки
        /// выбора стола из MRUK, магические кристаллы-маркеры углов и луч разметки.
        /// Кнопка «Переставить» вынесена на деревянную панель управления MrControlPanel.
        /// </summary>
        private static WorkbenchSetup CreateWorkbenchSetup(GameObject parent, RoomSurfaces surfaces, HandTips tips,
            WorkbenchArea area, GameSession session, Transform head, TableStrokeInput strokeInput)
        {
            GameObject setupObject = new GameObject("WorkbenchSetup");
            setupObject.transform.SetParent(parent.transform, false);
            WorkbenchSetup setup = setupObject.AddComponent<WorkbenchSetup>();

            TextMeshPro prompt = CreateText(setupObject, "Prompt", 0.2f, new Vector2(0.45f, 0.15f),
                new Vector3(0f, 1.4f, 0.6f));

            Color accept = new Color(0.24f, 0.62f, 0.34f);
            Color manual = new Color(0.24f, 0.48f, 0.78f);
            FingerButton acceptButton = CreateFingerButton(setupObject, "AcceptTableButton", "Да", accept, tips);
            FingerButton manualButton = CreateFingerButton(setupObject, "MarkManuallyButton", "Разметить\nсамому", manual, tips);

            Color markerColor = new Color(1f, 0.74f, 0.20f);
            Transform firstCorner = CreateCornerSigil(setupObject, "FirstCornerMarker", markerColor).transform;
            Transform secondCorner = CreateCornerSigil(setupObject, "SecondCornerMarker", markerColor).transform;
            Transform holdIndicator = CreateSphere(setupObject, "HoldIndicator", 0.02f, new Color(1f, 0.85f, 0.35f)).transform;

            LineRenderer markingBeam = CreateAdditiveLine(setupObject, "MarkingBeam", 0.005f,
                StrokeCoreMaterialPath, new Color(1f, 0.72f, 0.22f, 1f));
            markingBeam.enabled = false;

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
            SetReference(setupSerialized, "remarkButton", null);
            SetReference(setupSerialized, "firstCornerMarker", firstCorner);
            SetReference(setupSerialized, "secondCornerMarker", secondCorner);
            SetReference(setupSerialized, "holdIndicator", holdIndicator);
            SetReference(setupSerialized, "markingBeam", markingBeam);
            setupSerialized.ApplyModifiedPropertiesWithoutUndo();

            return setup;
        }

        private static GameObject CreateCornerSigil(GameObject parent, string name, Color color)
        {
            GameObject root = new GameObject(name);
            root.transform.SetParent(parent.transform, false);

            GameObject crystal = GameObject.CreatePrimitive(PrimitiveType.Cube);
            crystal.name = "SigilCrystal";
            crystal.transform.SetParent(root.transform, false);
            crystal.transform.localPosition = new Vector3(0f, 0.018f, 0f);
            crystal.transform.localRotation = Quaternion.Euler(45f, 45f, 45f);
            crystal.transform.localScale = Vector3.one * 0.022f;
            Object.DestroyImmediate(crystal.GetComponent<Collider>());
            crystal.GetComponent<Renderer>().sharedMaterial = CreateUnlitMaterial(color);

            LineRenderer ring = CreateLine(root, "SigilRing", 0.0025f, new Color(1f, 0.86f, 0.42f));
            ring.useWorldSpace = false;
            ring.loop = true;
            const int segments = 16;
            ring.positionCount = segments;
            for (int i = 0; i < segments; i++)
            {
                float a = (i / (float)segments) * Mathf.PI * 2f;
                ring.SetPosition(i, new Vector3(Mathf.Cos(a) * 0.028f, 0.003f, Mathf.Sin(a) * 0.028f));
            }

            return root;
        }

        /// <summary>
        /// Деревянная алхимическая доска заказа с пергаментным листом (CC0 Wood051 + Paper001),
        /// тёмно-коричневыми чернилами и 3D-декором (свиток и свеча Quaternius).
        /// </summary>
        private static Transform CreateOrderBoard(GameObject parent, GameSession session, MrGameBridge bridge,
            WorkbenchArea area, HandTips tips, DeliveryPortal portal = null)
        {
            GameObject boardRoot = new GameObject("OrderBoard");
            boardRoot.transform.SetParent(parent.transform, false);
            OrderBoard orderBoard = boardRoot.AddComponent<OrderBoard>();

            GameObject board = new GameObject("Board");
            board.transform.SetParent(boardRoot.transform, false);

            GameObject woodBoard = GameObject.CreatePrimitive(PrimitiveType.Cube);
            woodBoard.name = "WoodBoard";
            woodBoard.transform.SetParent(board.transform, false);
            woodBoard.transform.localPosition = new Vector3(0f, 0.17f, 0.011f);
            woodBoard.transform.localScale = new Vector3(0.58f, 0.42f, 0.014f);
            Object.DestroyImmediate(woodBoard.GetComponent<Collider>());
            woodBoard.GetComponent<Renderer>().sharedMaterial = GetOrCreateWoodMaterial()
                ?? CreateUnlitMaterial(new Color(0.24f, 0.16f, 0.10f));

            GameObject parchment = GameObject.CreatePrimitive(PrimitiveType.Quad);
            parchment.name = "Parchment";
            parchment.transform.SetParent(board.transform, false);
            parchment.transform.localPosition = new Vector3(0f, 0.17f, 0.003f);
            parchment.transform.localScale = new Vector3(0.51f, 0.35f, 1f);
            Object.DestroyImmediate(parchment.GetComponent<Collider>());
            parchment.GetComponent<Renderer>().sharedMaterial = GetOrCreateParchmentMaterial()
                ?? CreateUnlitMaterial(new Color(0.92f, 0.86f, 0.72f));
            AttachGoldenFrame(board.transform, new Vector3(0f, 0.17f, 0.002f), new Vector2(0.514f, 0.354f));

            Color sepiaInk = new Color(0.15f, 0.09f, 0.05f);

            TextMeshPro title = CreateText(board, "Title", 0.25f, new Vector2(0.44f, 0.04f), new Vector3(0f, 0.305f, 0f));
            title.color = sepiaInk;

            LineRenderer timerBar = CreateLine(board, "TimerBar", 0.008f, Color.white);
            timerBar.transform.localPosition = new Vector3(0f, 0.27f, -0.001f);
            timerBar.useWorldSpace = false;
            timerBar.positionCount = 2;
            timerBar.numCapVertices = 0;

            TextMeshPro details = CreateText(board, "Details", 0.165f, new Vector2(0.3f, 0.2f), new Vector3(-0.07f, 0.15f, 0f));
            details.alignment = TextAlignmentOptions.TopLeft;
            details.color = sepiaInk;

            LineRenderer runePreview = CreateLine(board, "RunePreview", 0.0045f, new Color(0.55f, 0.23f, 0.03f));
            runePreview.transform.localPosition = new Vector3(0.15f, 0.16f, -0.001f);
            runePreview.useWorldSpace = false;

            TextMeshPro status = CreateText(board, "Status", 0.155f, new Vector2(0.44f, 0.03f), new Vector3(0f, 0.03f, 0f));
            status.color = sepiaInk;

            TextMeshPro feedback = CreateText(board, "Feedback", 0.22f, new Vector2(0.72f, 0.06f), new Vector3(0f, 0.56f, 0f));
            feedback.gameObject.SetActive(false);

            FingerButton restartButton = CreateFingerButton(boardRoot, "RestartButton", "Заново",
                new Color(0.28f, 0.66f, 0.36f), tips);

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
            return board.transform;
        }

        /// <summary>
        /// Пространственный вихревой портал сдачи заказов (органический синий вихрь
        /// в стиле Rick &amp; Morty на базе шейдера RuneWorkbench/BlueVortexPortal).
        /// </summary>
        private static DeliveryPortal CreateDeliveryPortal(GameObject parent, GameSession session,
            WorkbenchArea area, WorkbenchAudio audio, WorkbenchVfx vfx)
        {
            GameObject portalRoot = new GameObject("DeliveryPortal");
            portalRoot.transform.SetParent(parent.transform, false);
            DeliveryPortal portal = portalRoot.AddComponent<DeliveryPortal>();

            GameObject visual = new GameObject("Visual");
            visual.transform.SetParent(portalRoot.transform, false);

            GameObject swirlObject = new GameObject("SwirlRing");
            swirlObject.transform.SetParent(visual.transform, false);
            swirlObject.transform.localPosition = new Vector3(0f, 0.19f, 0f);

            GameObject coreQuad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            coreQuad.name = "PortalCore";
            coreQuad.transform.SetParent(swirlObject.transform, false);
            coreQuad.transform.localScale = new Vector3(0.34f, 0.38f, 1f);
            Object.DestroyImmediate(coreQuad.GetComponent<Collider>());
            Material portalMat = GetOrCreateBlueVortexMaterial() ?? GetOrCreatePortalSwirlMaterial();
            if (portalMat != null)
            {
                coreQuad.GetComponent<Renderer>().sharedMaterial = portalMat;
            }

            ParticleSystem deliverySplash = CreatePortalCoinSplash(swirlObject.transform);

            TextMeshPro label = CreateText(visual, "PortalLabel", 0.16f, new Vector2(0.28f, 0.04f), new Vector3(0f, 0.41f, 0f));
            label.text = "Портал сдачи";
            label.color = new Color(0.65f, 0.94f, 1f);

            SerializedObject portalObject = new SerializedObject(portal);
            SetReference(portalObject, "session", session);
            SetReference(portalObject, "area", area);
            SetReference(portalObject, "audio", audio);
            SetReference(portalObject, "vfx", vfx);
            SetReference(portalObject, "portalVisual", visual.transform);
            SetReference(portalObject, "swirlRing", swirlObject.transform);
            SetReference(portalObject, "portalLabel", label);
            SetReference(portalObject, "deliverySplash", deliverySplash);
            portalObject.ApplyModifiedPropertiesWithoutUndo();

            visual.SetActive(false);
            return portal;
        }

        /// <summary>
        /// Веер из 8–12 вращающихся золотых 3D-монет (1 draw call через ParticleSystem Mesh),
        /// вылетающих из портала при сдаче артефакта и звонко отскакивающих от реального стола.
        /// </summary>
        private static ParticleSystem CreatePortalCoinSplash(Transform parent)
        {
            GameObject coinObj = new GameObject("PortalCoinSplash");
            coinObj.transform.SetParent(parent, false);
            coinObj.transform.localPosition = new Vector3(0f, 0f, -0.03f);
            coinObj.transform.localRotation = Quaternion.Euler(-32f, 123f, 0f);
            ParticleSystem ps = coinObj.AddComponent<ParticleSystem>();

            var main = ps.main;
            main.loop = false;
            main.playOnAwake = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.25f, 1.7f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.72f, 1.08f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.8f, 1.1f);
            main.gravityModifier = 1.15f;
            main.startRotation3D = true;
            main.startRotationX = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startRotationY = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startRotationZ = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = Color.white;
            main.maxParticles = 48;
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            var emission = ps.emission;
            emission.enabled = false;

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 16f;
            shape.radius = 0.025f;

            var rotOverLife = ps.rotationOverLifetime;
            rotOverLife.enabled = true;
            rotOverLife.separateAxes = true;
            AnimationCurve minSpin = new AnimationCurve(
                new Keyframe(0f, -1f),
                new Keyframe(0.35f, -0.85f),
                new Keyframe(0.8f, -0.15f),
                new Keyframe(1f, -0.05f));
            AnimationCurve maxSpin = new AnimationCurve(
                new Keyframe(0f, 1f),
                new Keyframe(0.35f, 0.85f),
                new Keyframe(0.8f, 0.15f),
                new Keyframe(1f, 0.05f));
            rotOverLife.x = new ParticleSystem.MinMaxCurve(9f, minSpin, maxSpin);
            rotOverLife.y = new ParticleSystem.MinMaxCurve(12f, minSpin, maxSpin);
            rotOverLife.z = new ParticleSystem.MinMaxCurve(8f, minSpin, maxSpin);

            var sizeOverLife = ps.sizeOverLifetime;
            sizeOverLife.enabled = true;
            AnimationCurve fadeCurve = new AnimationCurve(
                new Keyframe(0f, 0.85f),
                new Keyframe(0.06f, 1f),
                new Keyframe(0.84f, 1f),
                new Keyframe(1f, 0f));
            sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, fadeCurve);

            // Физический отскок золотых монет от плоскости реального стола!
            var collision = ps.collision;
            collision.enabled = true;
            collision.type = ParticleSystemCollisionType.Planes;
            collision.radiusScale = 0.026f;
            collision.bounce = 0.46f;
            collision.dampen = 0.30f;
            collision.lifetimeLoss = 0.05f;

            var renderer = ps.GetComponent<ParticleSystemRenderer>();
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;

            Mesh coinMesh = LoadGoldCoinMesh();
            Material coinMat = GetOrCreateGoldCoinMaterial();
            if (coinMesh != null && coinMat != null)
            {
                renderer.renderMode = ParticleSystemRenderMode.Mesh;
                renderer.mesh = coinMesh;
                renderer.sharedMaterial = coinMat;
                renderer.enableGPUInstancing = true;
            }
            else
            {
                renderer.renderMode = ParticleSystemRenderMode.Billboard;
                renderer.sharedMaterial = GetOrCreatePortalDropletsMaterial();
            }

            return ps;
        }

        private static Mesh LoadGoldCoinMesh()
        {
            ModelImporter imp = AssetImporter.GetAtPath(GoldCoinFbxPath) as ModelImporter;
            if (imp != null && (imp.materialImportMode != ModelImporterMaterialImportMode.None || !imp.bakeAxisConversion))
            {
                imp.materialImportMode = ModelImporterMaterialImportMode.None;
                imp.bakeAxisConversion = true;
                imp.importCameras = false;
                imp.importLights = false;
                imp.importAnimation = false;
                imp.SaveAndReimport();
            }

            Object[] subAssets = AssetDatabase.LoadAllAssetsAtPath(GoldCoinFbxPath);
            if (subAssets != null)
            {
                for (int i = 0; i < subAssets.Length; i++)
                {
                    if (subAssets[i] is Mesh mesh)
                    {
                        return mesh;
                    }
                }
            }

            Debug.LogWarning("[MrSceneGenerator] Не найден sub-asset Mesh внутри " + GoldCoinFbxPath);
            return null;
        }

        private static Material GetOrCreateGoldCoinMaterial()
        {
            ConfigureTextureImport(GoldCoinBaseTexPath, isNormal: false, maxSize: 256);
            ConfigureTextureImport(GoldCoinEmisTexPath, isNormal: false, maxSize: 256);

            Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null) return null;

            Material mat = GetOrCreateMaterialAsset(GoldCoinMaterialPath, shader);
            Texture2D baseTex = AssetDatabase.LoadAssetAtPath<Texture2D>(GoldCoinBaseTexPath);
            Texture2D emisTex = AssetDatabase.LoadAssetAtPath<Texture2D>(GoldCoinEmisTexPath);

            if (baseTex != null && mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", baseTex);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0.35f);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.65f);
            if (emisTex != null && mat.HasProperty("_EmissionMap"))
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetTexture("_EmissionMap", emisTex);
                mat.SetColor("_EmissionColor", Color.white * 1.15f);
            }
            mat.enableInstancing = true;

            EditorUtility.SetDirty(mat);
            AssetDatabase.SaveAssets();
            return mat;
        }

        private static Material GetOrCreatePortalDropletsMaterial()
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                ?? Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null)
            {
                return null;
            }

            TextureImporter imp = AssetImporter.GetAtPath(PortalDropletTexturePath) as TextureImporter;
            if (imp != null && (!imp.alphaIsTransparency || imp.mipmapEnabled || imp.maxTextureSize > 256))
            {
                imp.alphaIsTransparency = true;
                imp.mipmapEnabled = false;
                imp.maxTextureSize = 256;
                imp.SaveAndReimport();
            }

            Material mat = GetOrCreateMaterialAsset(PortalDropletsMaterialPath, shader);
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", 0f);
            mat.SetFloat("_ColorMode", 0f);
            mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            mat.SetFloat("_ZWrite", 0f);
            mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");

            Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(PortalDropletTexturePath)
                            ?? AssetDatabase.LoadAssetAtPath<Texture2D>(VfxFolder + "/VFX_WeldSpark.png");
            if (tex != null)
            {
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
                if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
            }

            Color tint = new Color(0.55f, 0.94f, 1f, 1f);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", tint);
            mat.color = tint;

            EditorUtility.SetDirty(mat);
            AssetDatabase.SaveAssets();
            return mat;
        }

        /// <summary>
        /// Эргономичная алхимическая лавка справа от верстака:
        /// 3D-образцы на витрине (можно брать щипком!), быстрые кнопки «Купить» с автоповтором,
        /// возврат покупок и 3 улучшения мастерской.
        /// </summary>
        private static Transform CreateShop(GameObject parent, GameSession session, MrGameBridge bridge,
            WorkbenchArea area, HandTips tips, DeliveryPortal portal, WorkbenchAudio audio, IngredientData[] ingredients)
        {
            const float width = 0.38f;
            const float rowStep = 0.058f;
            const float upgradesRow = 0.052f;
            const float returnRow = 0.106f;
            const float firstRowAboveReturn = 0.062f;

            GameObject shopRoot = new GameObject("Shop");
            shopRoot.transform.SetParent(parent.transform, false);
            IngredientShop shop = shopRoot.AddComponent<IngredientShop>();

            GameObject shelf = new GameObject("Shelf");
            shelf.transform.SetParent(shopRoot.transform, false);

            float bottomIngredientRow = returnRow + firstRowAboveReturn;
            float topRow = bottomIngredientRow + (ingredients.Length - 1) * rowStep;
            float walletHeight = topRow + 0.052f;
            float panelHeight = walletHeight + 0.036f;

            GameObject woodShelf = GameObject.CreatePrimitive(PrimitiveType.Cube);
            woodShelf.name = "Panel";
            woodShelf.transform.SetParent(shelf.transform, false);
            woodShelf.transform.localPosition = new Vector3(0f, panelHeight * 0.5f, 0.015f);
            woodShelf.transform.localScale = new Vector3(width + 0.054f, panelHeight + 0.052f, 0.016f);
            Object.DestroyImmediate(woodShelf.GetComponent<Collider>());
            woodShelf.GetComponent<Renderer>().sharedMaterial = GetOrCreateWoodMaterial()
                ?? CreateUnlitMaterial(new Color(0.24f, 0.16f, 0.10f));
            AttachGoldenFrame(shelf.transform, new Vector3(0f, panelHeight * 0.5f, 0.006f),
                new Vector2(width + 0.040f, panelHeight + 0.038f));

            TextMeshPro wallet = CreateText(shelf, "Wallet", 0.175f, new Vector2(width - 0.02f, 0.03f),
                new Vector3(0f, walletHeight, 0f));
            wallet.color = new Color(1f, 0.88f, 0.48f);

            SerializedObject shopObject = new SerializedObject(shop);
            SerializedProperty slots = shopObject.FindProperty("slots");
            slots.arraySize = ingredients.Length;

            Color buy = new Color(0.52f, 0.35f, 0.14f);
            Color warmCream = new Color(0.98f, 0.94f, 0.85f);

            for (int i = 0; i < ingredients.Length; i++)
            {
                IngredientData ingredient = ingredients[i];
                float y = topRow - i * rowStep;

                // Вращающийся 3D-образец ингредиента на левом крае строки (можно купить щипком!)
                Transform displayModel = AttachShowcaseSample(shelf.transform, "Sample_" + ingredient.id,
                    ingredient.prefab, new Vector3(-0.155f, y, -0.022f), 0.044f);

                TextMeshPro name = CreateText(shelf, "Name_" + ingredient.id, 0.15f, new Vector2(0.18f, 0.048f),
                    new Vector3(-0.025f, y, 0f));
                name.alignment = TextAlignmentOptions.Left;
                name.color = warmCream;
                name.text = ingredient.displayName;

                // Быстрый тактильный тап (0.09 с) + автоповтор при удержании для удобной покупки 2–3 штук!
                FingerButton button = CreateFlatButton(shelf, "Buy_" + ingredient.id, "Купить",
                    new Vector2(0.092f, 0.036f), buy, tips, holdTime: 0.09f, fontSize: 0.15f,
                    enableHoldRepeat: true, releaseCooldown: 0.24f);
                button.transform.localPosition = new Vector3(0.132f, y, 0f);

                SerializedProperty slot = slots.GetArrayElementAtIndex(i);
                slot.FindPropertyRelative("ingredient").objectReferenceValue = ingredient;
                slot.FindPropertyRelative("button").objectReferenceValue = button;
                slot.FindPropertyRelative("label").objectReferenceValue = name;
                slot.FindPropertyRelative("displayModel").objectReferenceValue = displayModel;
            }

            FingerButton returnButton = CreateFlatButton(shelf, "ReturnButton", "Вернуть покупки",
                new Vector2(0.24f, 0.032f), new Color(0.58f, 0.16f, 0.14f), tips, holdTime: 0.25f, fontSize: 0.145f);
            returnButton.transform.localPosition = new Vector3(0f, returnRow, 0f);

            // 3 компактные кнопки улучшений мастерской внизу лавки
            Vector2 upgSize = new Vector2(0.118f, 0.034f);
            FingerButton upgTime = CreateFlatButton(shelf, "UpgradeTime", "+15с (35)",
                upgSize, new Color(0.20f, 0.42f, 0.56f), tips, holdTime: 0.28f, fontSize: 0.115f);
            upgTime.transform.localPosition = new Vector3(-0.125f, upgradesRow, 0f);

            FingerButton upgPortal = CreateFlatButton(shelf, "UpgradePortal", "Магнит (40)",
                upgSize, new Color(0.16f, 0.46f, 0.48f), tips, holdTime: 0.28f, fontSize: 0.115f);
            upgPortal.transform.localPosition = new Vector3(0f, upgradesRow, 0f);

            FingerButton upgRep = CreateFlatButton(shelf, "UpgradeRep", "+1 Реп (50)",
                upgSize, new Color(0.32f, 0.48f, 0.22f), tips, holdTime: 0.28f, fontSize: 0.115f);
            upgRep.transform.localPosition = new Vector3(0.125f, upgradesRow, 0f);

            SetReference(shopObject, "returnButton", returnButton);
            SetReference(shopObject, "upgradeTimeButton", upgTime);
            SetReference(shopObject, "upgradeTimeLabel", upgTime.GetComponentInChildren<TMP_Text>(true));
            SetReference(shopObject, "upgradePortalButton", upgPortal);
            SetReference(shopObject, "upgradePortalLabel", upgPortal.GetComponentInChildren<TMP_Text>(true));
            SetReference(shopObject, "upgradeRepButton", upgRep);
            SetReference(shopObject, "upgradeRepLabel", upgRep.GetComponentInChildren<TMP_Text>(true));
            SetReference(shopObject, "session", session);
            SetReference(shopObject, "bridge", bridge);
            SetReference(shopObject, "area", area);
            SetReference(shopObject, "hands", tips);
            SetReference(shopObject, "portal", portal);
            SetReference(shopObject, "audio", audio);
            SetReference(shopObject, "shelf", shelf.transform);
            SetReference(shopObject, "wallet", wallet);
            shopObject.ApplyModifiedPropertiesWithoutUndo();

            shelf.SetActive(false);
            return shelf.transform;
        }

        private static Transform AttachShowcaseSample(Transform parent, string name, GameObject prefab,
            Vector3 localPos, float targetSize)
        {
            if (prefab == null)
            {
                return null;
            }

            GameObject holder = new GameObject(name);
            holder.transform.SetParent(parent, false);
            holder.transform.localPosition = localPos;

            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, holder.transform);
            instance.transform.localPosition = Vector3.zero;
            instance.transform.localRotation = Quaternion.identity;
            instance.transform.localScale = Vector3.one;

            foreach (Collider c in instance.GetComponentsInChildren<Collider>(true))
            {
                Object.DestroyImmediate(c);
            }

            Renderer[] rends = instance.GetComponentsInChildren<Renderer>(true);
            Bounds bounds = new Bounds(Vector3.zero, Vector3.zero);
            bool hasBounds = false;
            for (int i = 0; i < rends.Length; i++)
            {
                rends[i].shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                rends[i].receiveShadows = false;
                if (!hasBounds) { bounds = rends[i].bounds; hasBounds = true; }
                else { bounds.Encapsulate(rends[i].bounds); }
            }

            if (hasBounds)
            {
                float maxDim = Mathf.Max(bounds.size.x, Mathf.Max(bounds.size.y, bounds.size.z));
                if (maxDim > 0.0001f)
                {
                    float scale = targetSize / maxDim;
                    instance.transform.localScale = Vector3.one * scale;
                    Vector3 centerLocal = holder.transform.InverseTransformPoint(bounds.center);
                    instance.transform.localPosition = -centerLocal * scale;
                }
            }

            return holder.transform;
        }

        /// <summary>Обучающая голограмма руны прямо на столе для первых двух заказов.</summary>
        private static void CreateRuneTutorialGuide(GameObject parent, GameSession session,
            WorkbenchArea area, TableStrokeInput strokeInput)
        {
            GameObject guideObj = new GameObject("RuneTutorialGuide");
            guideObj.transform.SetParent(parent.transform, false);
            RuneTutorialGuide guide = guideObj.AddComponent<RuneTutorialGuide>();

            LineRenderer line = CreateAdditiveLine(guideObj, "TutorialRuneLine", 0.008f,
                TutorialGuideMaterialPath, new Color(0.45f, 0.94f, 1.0f, 0.45f));
            line.useWorldSpace = false;
            line.enabled = false;

            SerializedObject so = new SerializedObject(guide);
            SetReference(so, "session", session);
            SetReference(so, "area", area);
            SetReference(so, "strokeInput", strokeInput);
            SetReference(so, "guideLine", line);
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>
        /// Отдельное плавающее меню настроек (открывается жестом левой руки Quest или кнопкой «Настройки»):
        /// 3D-ползунки громкости эффектов и музыки, переключатель обучения, статистика рекордов,
        /// перестановка стола, закрытие и выход.
        /// </summary>
        private static LeftHandSettingsMenu CreateLeftHandSettingsMenu(GameObject parent, HandTips tips,
            Transform head, GameSession session, WorkbenchSetup setup, WorkbenchAudio audio,
            MrGameBridge bridge, TableStrokeInput strokeInput)
        {
            GameObject root = new GameObject("LeftHandSettingsMenu");
            root.transform.SetParent(parent.transform, false);
            LeftHandSettingsMenu menu = root.AddComponent<LeftHandSettingsMenu>();

            GameObject menuRoot = new GameObject("MenuRoot");
            menuRoot.transform.SetParent(root.transform, false);

            GameObject woodBg = GameObject.CreatePrimitive(PrimitiveType.Cube);
            woodBg.name = "WoodBoard";
            woodBg.transform.SetParent(menuRoot.transform, false);
            woodBg.transform.localPosition = new Vector3(0f, 0f, 0.012f);
            woodBg.transform.localScale = new Vector3(0.42f, 0.36f, 0.014f);
            Object.DestroyImmediate(woodBg.GetComponent<Collider>());
            woodBg.GetComponent<Renderer>().sharedMaterial = GetOrCreateWoodMaterial()
                ?? CreateUnlitMaterial(new Color(0.24f, 0.16f, 0.10f));

            GameObject parchment = GameObject.CreatePrimitive(PrimitiveType.Quad);
            parchment.name = "Parchment";
            parchment.transform.SetParent(menuRoot.transform, false);
            parchment.transform.localPosition = new Vector3(0f, 0f, 0.003f);
            parchment.transform.localScale = new Vector3(0.37f, 0.31f, 1f);
            Object.DestroyImmediate(parchment.GetComponent<Collider>());
            parchment.GetComponent<Renderer>().sharedMaterial = GetOrCreateParchmentMaterial()
                ?? CreateUnlitMaterial(new Color(0.92f, 0.86f, 0.72f));
            AttachGoldenFrame(menuRoot.transform, new Vector3(0f, 0f, 0.002f), new Vector2(0.374f, 0.314f));

            Color sepia = new Color(0.15f, 0.09f, 0.05f);
            TextMeshPro header = CreateText(menuRoot, "Header", 0.20f, new Vector2(0.34f, 0.036f), new Vector3(0f, 0.125f, 0f));
            header.text = "Настройки мастерской";
            header.color = sepia;

            FingerSlider sfxSlider = CreateFingerSlider(menuRoot, "SfxSlider", "Эффекты", 0.24f, tips, new Vector3(0f, 0.062f, 0f));
            FingerSlider musicSlider = CreateFingerSlider(menuRoot, "MusicSlider", "Музыка", 0.24f, tips, new Vector3(0f, 0.002f, 0f));

            FingerButton tutorialButton = CreateFlatButton(menuRoot, "TutorialButton", "Обучение: Вкл",
                new Vector2(0.22f, 0.036f), new Color(0.18f, 0.44f, 0.52f), tips, 0.25f, 0.14f, touchDepth: 0.11f);
            tutorialButton.transform.localPosition = new Vector3(0f, -0.052f, 0f);

            TextMeshPro stats = CreateText(menuRoot, "Stats", 0.125f, new Vector2(0.35f, 0.03f), new Vector3(0f, -0.092f, 0f));
            stats.text = "Рекорд монет: 0   ·   Заказов: 0";
            stats.color = sepia;

            Vector2 smallBtn = new Vector2(0.106f, 0.036f);
            FingerButton remarkBtn = CreateFlatButton(menuRoot, "MenuRemarkBtn", "Переставить",
                smallBtn, new Color(0.56f, 0.36f, 0.14f), tips, 0.45f, 0.115f, touchDepth: 0.11f);
            remarkBtn.transform.localPosition = new Vector3(-0.116f, -0.128f, 0f);

            FingerButton closeBtn = CreateFlatButton(menuRoot, "MenuCloseBtn", "Закрыть",
                smallBtn, new Color(0.18f, 0.48f, 0.32f), tips, 0.22f, 0.13f, touchDepth: 0.11f);
            closeBtn.transform.localPosition = new Vector3(0f, -0.128f, 0f);

            FingerButton exitBtn = CreateFlatButton(menuRoot, "MenuExitBtn", "Выход",
                smallBtn, new Color(0.58f, 0.16f, 0.16f), tips, 0.55f, 0.13f, touchDepth: 0.11f);
            exitBtn.transform.localPosition = new Vector3(0.116f, -0.128f, 0f);

            SerializedObject so = new SerializedObject(menu);
            SetReference(so, "hands", tips);
            SetReference(so, "head", head);
            SetReference(so, "session", session);
            SetReference(so, "setup", setup);
            SetReference(so, "audio", audio);
            SetReference(so, "bridge", bridge);
            SetReference(so, "strokeInput", strokeInput);
            SetReference(so, "menuRoot", menuRoot.transform);
            SetReference(so, "sfxSlider", sfxSlider);
            SetReference(so, "musicSlider", musicSlider);
            SetReference(so, "tutorialButton", tutorialButton);
            SetReference(so, "tutorialLabel", tutorialButton.GetComponentInChildren<TMP_Text>(true));
            SetReference(so, "statsLabel", stats);
            SetReference(so, "remarkButton", remarkBtn);
            SetReference(so, "closeButton", closeBtn);
            SetReference(so, "exitButton", exitBtn);
            so.ApplyModifiedPropertiesWithoutUndo();

            menuRoot.SetActive(false);
            return menu;
        }

        private static FingerSlider CreateFingerSlider(GameObject parent, string name, string prefix,
            float width, HandTips tips, Vector3 localPos)
        {
            GameObject sliderObj = new GameObject(name);
            sliderObj.transform.SetParent(parent.transform, false);
            sliderObj.transform.localPosition = localPos;

            Color sepia = new Color(0.15f, 0.09f, 0.05f);
            TextMeshPro label = CreateText(sliderObj, "Label", 0.13f, new Vector2(width + 0.06f, 0.025f), new Vector3(0f, 0.022f, -0.002f));
            label.color = sepia;
            label.text = prefix + ": 85%";

            GameObject track = GameObject.CreatePrimitive(PrimitiveType.Cube);
            track.name = "Track";
            track.transform.SetParent(sliderObj.transform, false);
            track.transform.localPosition = new Vector3(0f, -0.006f, -0.002f);
            track.transform.localScale = new Vector3(width, 0.009f, 0.006f);
            Object.DestroyImmediate(track.GetComponent<Collider>());
            track.GetComponent<Renderer>().sharedMaterial = CreateUnlitMaterial(new Color(0.32f, 0.24f, 0.16f));

            GameObject fill = GameObject.CreatePrimitive(PrimitiveType.Cube);
            fill.name = "Fill";
            fill.transform.SetParent(sliderObj.transform, false);
            fill.transform.localPosition = new Vector3(0f, -0.006f, -0.004f);
            fill.transform.localScale = new Vector3(width * 0.85f, 0.011f, 0.007f);
            Object.DestroyImmediate(fill.GetComponent<Collider>());
            fill.GetComponent<Renderer>().sharedMaterial = CreateUnlitMaterial(new Color(0.86f, 0.56f, 0.12f));

            GameObject handle = CreateSphere(sliderObj, "Handle", 0.024f, new Color(1f, 0.84f, 0.34f));
            handle.transform.localPosition = new Vector3(width * 0.35f, -0.006f, -0.009f);

            FingerSlider slider = sliderObj.AddComponent<FingerSlider>();
            SerializedObject so = new SerializedObject(slider);
            SetReference(so, "hands", tips);
            SetReference(so, "fillBar", fill.transform);
            SetReference(so, "handle", handle.transform);
            SetReference(so, "valueLabel", label);
            so.FindProperty("width").floatValue = width;
            so.FindProperty("labelPrefix").stringValue = prefix;
            so.ApplyModifiedPropertiesWithoutUndo();

            return slider;
        }

        /// <summary>
        /// Компактная деревянная панель системного управления: Пауза/Старт, Звук, Настройки, Выход.
        /// Закрывает требования проекта MR к управлению сессией, звуком, калибровкой и выходом.
        /// </summary>
        private static Transform CreateControlPanel(GameObject parent, GameSession session, WorkbenchArea area,
            WorkbenchSetup setup, WorkbenchAudio audio, HandTips tips, LeftHandSettingsMenu settingsMenu)
        {
            GameObject root = new GameObject("ControlPanel");
            root.transform.SetParent(parent.transform, false);
            MrControlPanel panel = root.AddComponent<MrControlPanel>();

            GameObject panelRoot = new GameObject("PanelRoot");
            panelRoot.transform.SetParent(root.transform, false);

            GameObject woodBar = GameObject.CreatePrimitive(PrimitiveType.Cube);
            woodBar.name = "WoodBar";
            woodBar.transform.SetParent(panelRoot.transform, false);
            woodBar.transform.localPosition = new Vector3(0f, 0f, 0.011f);
            woodBar.transform.localScale = new Vector3(0.49f, 0.072f, 0.012f);
            Object.DestroyImmediate(woodBar.GetComponent<Collider>());
            woodBar.GetComponent<Renderer>().sharedMaterial = GetOrCreateWoodMaterial()
                ?? CreateUnlitMaterial(new Color(0.24f, 0.16f, 0.10f));
            AttachGoldenFrame(panelRoot.transform, new Vector3(0f, 0f, 0.004f), new Vector2(0.48f, 0.064f));

            Vector2 btnSize = new Vector2(0.106f, 0.042f);
            FingerButton pauseButton = CreateFlatButton(panelRoot, "PauseButton", "Пауза",
                btnSize, new Color(0.22f, 0.36f, 0.50f), tips, 0.30f, 0.135f);
            pauseButton.transform.localPosition = new Vector3(-0.174f, 0f, 0f);

            FingerButton soundButton = CreateFlatButton(panelRoot, "SoundButton", "Звук: Вкл",
                btnSize, new Color(0.18f, 0.42f, 0.34f), tips, 0.30f, 0.125f);
            soundButton.transform.localPosition = new Vector3(-0.058f, 0f, 0f);

            FingerButton settingsButton = CreateFlatButton(panelRoot, "SettingsButton", "Настройки",
                btnSize, new Color(0.56f, 0.36f, 0.14f), tips, 0.30f, 0.12f);
            settingsButton.transform.localPosition = new Vector3(0.058f, 0f, 0f);

            FingerButton exitButton = CreateFlatButton(panelRoot, "ExitButton", "Выход",
                btnSize, new Color(0.58f, 0.16f, 0.16f), tips, 0.60f, 0.135f);
            exitButton.transform.localPosition = new Vector3(0.174f, 0f, 0f);

            SerializedObject panelObj = new SerializedObject(panel);
            SetReference(panelObj, "session", session);
            SetReference(panelObj, "area", area);
            SetReference(panelObj, "setup", setup);
            SetReference(panelObj, "audio", audio);
            SetReference(panelObj, "settingsMenu", settingsMenu);
            SetReference(panelObj, "panelRoot", panelRoot.transform);
            SetReference(panelObj, "pauseButton", pauseButton);
            SetReference(panelObj, "pauseLabel", pauseButton.GetComponentInChildren<TMP_Text>(true));
            SetReference(panelObj, "pauseButtonRenderer", pauseButton.transform.Find("Visual")?.GetComponent<Renderer>());
            SetReference(panelObj, "soundButton", soundButton);
            SetReference(panelObj, "soundLabel", soundButton.GetComponentInChildren<TMP_Text>(true));
            SetReference(panelObj, "soundButtonRenderer", soundButton.transform.Find("Visual")?.GetComponent<Renderer>());
            SetReference(panelObj, "settingsButton", settingsButton);
            SetReference(panelObj, "remarkButton", null);
            SetReference(panelObj, "exitButton", exitButton);
            panelObj.ApplyModifiedPropertiesWithoutUndo();

            panelRoot.SetActive(false);
            return panelRoot.transform;
        }

        /// <summary>
        /// Резная деревянная боковая ручка с бронзовыми ободками и креплениями для свободного
        /// перетаскивания MR-окна (OrderBoard или Shop) в любую удобную точку пространства.
        /// </summary>
        private static void AttachWoodenDragHandle(Transform windowTransform, string name, Vector3 localPos,
            bool isLeftSide, Transform companion, HandTips tips, MrGameBridge bridge, TableStrokeInput strokeInput,
            WorkbenchAudio audio, WorkbenchArea area, Transform head, float pitchDegrees)
        {
            if (windowTransform == null)
            {
                return;
            }

            GameObject handleRoot = new GameObject(name);
            handleRoot.transform.SetParent(windowTransform, false);
            handleRoot.transform.localPosition = localPos;

            GameObject visual = new GameObject("Visual");
            visual.transform.SetParent(handleRoot.transform, false);

            Material woodMat = GetOrCreateWoodMaterial() ?? CreateUnlitMaterial(new Color(0.42f, 0.28f, 0.16f));
            Material bronzeMat = CreateUnlitMaterial(new Color(0.95f, 0.74f, 0.24f));

            // Основной деревянный брусок-ручка
            GameObject grip = GameObject.CreatePrimitive(PrimitiveType.Cube);
            grip.name = "WoodGrip";
            grip.transform.SetParent(visual.transform, false);
            grip.transform.localScale = new Vector3(0.034f, 0.175f, 0.024f);
            Object.DestroyImmediate(grip.GetComponent<Collider>());
            grip.GetComponent<Renderer>().sharedMaterial = woodMat;

            // Центральное золотое декоративное кольцо для высокой читаемости на любом фоне
            GameObject centerBand = GameObject.CreatePrimitive(PrimitiveType.Cube);
            centerBand.name = "CenterBand";
            centerBand.transform.SetParent(visual.transform, false);
            centerBand.transform.localPosition = Vector3.zero;
            centerBand.transform.localScale = new Vector3(0.038f, 0.012f, 0.026f);
            Object.DestroyImmediate(centerBand.GetComponent<Collider>());
            centerBand.GetComponent<Renderer>().sharedMaterial = bronzeMat;

            // Бронзовые декоративные наконечники сверху и снизу ручки
            for (int sign = -1; sign <= 1; sign += 2)
            {
                GameObject cap = GameObject.CreatePrimitive(PrimitiveType.Cube);
                cap.name = sign > 0 ? "TopCap" : "BottomCap";
                cap.transform.SetParent(visual.transform, false);
                cap.transform.localPosition = new Vector3(0f, sign * 0.090f, 0f);
                cap.transform.localScale = new Vector3(0.042f, 0.016f, 0.028f);
                Object.DestroyImmediate(cap.GetComponent<Collider>());
                cap.GetComponent<Renderer>().sharedMaterial = bronzeMat;

                // Крепёжные деревянные кронштейны к раме окна
                GameObject peg = GameObject.CreatePrimitive(PrimitiveType.Cube);
                peg.name = sign > 0 ? "TopPeg" : "BottomPeg";
                peg.transform.SetParent(visual.transform, false);
                float pegDir = isLeftSide ? 1f : -1f;
                peg.transform.localPosition = new Vector3(pegDir * 0.024f, sign * 0.062f, 0f);
                peg.transform.localScale = new Vector3(0.038f, 0.016f, 0.016f);
                Object.DestroyImmediate(peg.GetComponent<Collider>());
                peg.GetComponent<Renderer>().sharedMaterial = woodMat;
            }

            WindowDragHandle drag = handleRoot.AddComponent<WindowDragHandle>();
            SerializedObject so = new SerializedObject(drag);
            SetReference(so, "targetWindow", windowTransform);
            SetReference(so, "syncedCompanion", companion);
            SetReference(so, "hands", tips);
            SetReference(so, "bridge", bridge);
            SetReference(so, "strokeInput", strokeInput);
            SetReference(so, "audio", audio);
            SetReference(so, "area", area);
            SetReference(so, "head", head);
            SetReference(so, "handleVisual", visual.transform);
            so.FindProperty("pitchDegrees").floatValue = pitchDegrees;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>Назначает брендинг и 512px-иконку приложения для библиотеки Meta Quest 3.</summary>
        private static void ConfigureAppBranding()
        {
            PlayerSettings.companyName = "RuneWorkbench";
            PlayerSettings.productName = "RuneWorkbench";
            PlayerSettings.SetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.Android, "com.RuneWorkbench.MR");

            TextureImporter imp = AssetImporter.GetAtPath(AppIconPath) as TextureImporter;
            if (imp != null && (imp.maxTextureSize != 512 || imp.mipmapEnabled))
            {
                imp.maxTextureSize = 512;
                imp.mipmapEnabled = false;
                imp.SaveAndReimport();
            }

            Texture2D icon = AssetDatabase.LoadAssetAtPath<Texture2D>(AppIconPath);
            if (icon != null)
            {
                PlayerSettings.SetIcons(UnityEditor.Build.NamedBuildTarget.Unknown, new[] { icon }, IconKind.Any);
            }
        }

        /// <summary>
        /// Плоская кнопка — цветная табличка с надписью. Нажимается в любом
        /// месте таблички: чувствительная коробка чуть шире самой кнопки и
        /// захватывает несколько сантиметров перед ней и за ней.
        /// </summary>
        private static FingerButton CreateFlatButton(GameObject parent, string name, string label, Vector2 size,
            Color color, HandTips tips, float holdTime = 0.35f, float fontSize = 0.17f,
            bool enableHoldRepeat = false, float releaseCooldown = 0.65f, float touchDepth = 0.06f)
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
            TextMeshPro text = CreateText(buttonObject, "Label", fontSize, size, new Vector3(0f, 0f, -0.006f));
            text.text = label;

            FingerButton button = buttonObject.AddComponent<FingerButton>();
            SerializedObject buttonSerialized = new SerializedObject(button);
            SetReference(buttonSerialized, "hands", tips);
            SetReference(buttonSerialized, "visual", plate.transform);
            buttonSerialized.FindProperty("holdTime").floatValue = holdTime;
            buttonSerialized.FindProperty("releaseCooldown").floatValue = releaseCooldown;
            buttonSerialized.FindProperty("enableHoldRepeat").boolValue = enableHoldRepeat;
            buttonSerialized.FindProperty("box").vector3Value = new Vector3(size.x + 0.01f, size.y + 0.01f, touchDepth);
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

            TMP_FontAsset customFont = GetOrCreateCustomFontAsset();
            Material material = GetStereoTextMaterial();
            if (material != null)
            {
                text.font = customFont != null ? customFont : TMP_Settings.defaultFontAsset;
                text.fontSharedMaterial = material;
            }
            text.rectTransform.sizeDelta = size;
            text.fontSize = fontSize;
            text.alignment = TextAlignmentOptions.Center;
            text.textWrappingMode = TextWrappingModes.Normal;
            text.color = Color.white;
            return text;
        }

        private static TMP_FontAsset _cachedCustomFont;

        /// <summary>
        /// Создаёт или загружает TMP_FontAsset на базе строго CC0-шрифта Liber-Struct.ttf
        /// (ggbotnet/fonts-cc0, полная кириллица) с предзапечённым кириллическим атласом
        /// и назначает его шрифтом по умолчанию в TMP Settings для всех рантайм-подписей.
        /// </summary>
        private static TMP_FontAsset GetOrCreateCustomFontAsset()
        {
            if (_cachedCustomFont != null)
            {
                return _cachedCustomFont;
            }

            TMP_FontAsset fontAsset = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(CustomFontAssetPath);
            if (fontAsset != null && (fontAsset.characterTable == null || fontAsset.characterTable.Count < 60 ||
                fontAsset.atlasTexture == null || fontAsset.atlasTexture.width < 512))
            {
                AssetDatabase.DeleteAsset(CustomFontAssetPath);
                fontAsset = null;
            }

            if (fontAsset == null)
            {
                Font sourceFont = AssetDatabase.LoadAssetAtPath<Font>(CustomFontTtfPath);
                if (sourceFont == null)
                {
                    Debug.LogWarning("Не найден CC0-шрифт " + CustomFontTtfPath + " — используется стандартный шрифт TMP");
                    return TMP_Settings.defaultFontAsset;
                }

                fontAsset = TMP_FontAsset.CreateFontAsset(
                    sourceFont,
                    48,
                    5,
                    UnityEngine.TextCore.LowLevel.GlyphRenderMode.SDFAA,
                    1024,
                    1024,
                    AtlasPopulationMode.Dynamic,
                    true);

                if (fontAsset == null)
                {
                    return TMP_Settings.defaultFontAsset;
                }

                fontAsset.name = "LiberStruct_SDF";

                const string allChars =
                    "АБВГДЕЁЖЗИЙКЛМНОПРСТУФХЦЧШЩЪЫЬЭЮЯ" +
                    "абвгдеёжзийклмнопрстуфхцчшщъыьэюя" +
                    "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz" +
                    "0123456789 .,!?:;-—–+()[]/\\•·…×«»\"'%#";
                fontAsset.TryAddCharacters(allChars, out string missingChars);
                if (!string.IsNullOrEmpty(missingChars))
                {
                    Debug.LogWarning("В шрифте Liber Struct отсутствуют символы: " + missingChars);
                }

                if (fontAsset.characterTable != null && fontAsset.characterTable.Count >= 60 &&
                    fontAsset.atlasTexture != null && fontAsset.atlasTexture.width >= 512)
                {
                    fontAsset.atlasPopulationMode = AtlasPopulationMode.Static;
                }

                Debug.Log($"[MrSceneGenerator] LiberStruct_SDF создан: {fontAsset.characterTable?.Count ?? 0} символов, " +
                          $"атлас {fontAsset.atlasTexture?.width ?? 0}x{fontAsset.atlasTexture?.height ?? 0}");

                AssetDatabase.CreateAsset(fontAsset, CustomFontAssetPath);
                if (fontAsset.atlasTexture != null)
                {
                    fontAsset.atlasTexture.name = "LiberStruct_SDF Atlas";
                    AssetDatabase.AddObjectToAsset(fontAsset.atlasTexture, fontAsset);
                }
                if (fontAsset.material != null)
                {
                    fontAsset.material.name = "LiberStruct_SDF Material";
                    AssetDatabase.AddObjectToAsset(fontAsset.material, fontAsset);
                }

                SerializedObject fontSo = new SerializedObject(fontAsset);
                SerializedProperty clearProp = fontSo.FindProperty("m_ClearDynamicDataOnBuild");
                if (clearProp != null)
                {
                    clearProp.boolValue = false;
                    fontSo.ApplyModifiedPropertiesWithoutUndo();
                }

                EditorUtility.SetDirty(fontAsset);
                AssetDatabase.SaveAssets();
            }

            // Назначаем шрифт по умолчанию в TMP Settings, чтобы рантайм-подписи (WorkbenchItems, CraftedArtifact)
            // автоматически совпадали с атласом Text_URP.mat!
            Object tmpSettings = AssetDatabase.LoadAssetAtPath<Object>(TmpSettingsPath);
            if (tmpSettings != null)
            {
                SerializedObject so = new SerializedObject(tmpSettings);
                SerializedProperty defProp = so.FindProperty("m_defaultFontAsset");
                if (defProp != null && defProp.objectReferenceValue != fontAsset)
                {
                    defProp.objectReferenceValue = fontAsset;
                    so.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(tmpSettings);
                    AssetDatabase.SaveAssets();
                }
            }

            _cachedCustomFont = fontAsset;
            return fontAsset;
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
            Shader shader = AssetDatabase.LoadAssetAtPath<Shader>(TmpUrpShaderPath);
            TMP_FontAsset font = GetOrCreateCustomFontAsset() ?? TMP_Settings.defaultFontAsset;
            if (shader == null || font == null || font.material == null)
            {
                Debug.LogWarning("Ресурсы TextMeshPro ещё импортируются — текст будет виден одним глазом. " +
                                 "Пересоберите MR-сцену ещё раз");
                return null;
            }

            Material material = AssetDatabase.LoadAssetAtPath<Material>(TextMaterialPath);
            if (material == null)
            {
                material = new Material(font.material);
                material.name = "Text_URP";
                material.shader = shader;

                if (!AssetDatabase.IsValidFolder(TextMaterialFolder))
                {
                    AssetDatabase.CreateFolder("Assets/_Project/Art", "Materials");
                }

                AssetDatabase.CreateAsset(material, TextMaterialPath);
            }
            else
            {
                // Всегда синхронизируем атлас и параметры SDF с текущим шрифтом (например, при переходе на Liber Struct)
                material.shader = shader;
                if (font.atlasTexture != null && material.HasProperty("_MainTex"))
                {
                    material.SetTexture("_MainTex", font.atlasTexture);
                }
                string[] floatProps = { "_TextureWidth", "_TextureHeight", "_GradientScale", "_ScaleRatioA", "_ScaleRatioB", "_ScaleRatioC", "_WeightNormal", "_WeightBold" };
                for (int i = 0; i < floatProps.Length; i++)
                {
                    if (font.material.HasProperty(floatProps[i]) && material.HasProperty(floatProps[i]))
                    {
                        material.SetFloat(floatProps[i], font.material.GetFloat(floatProps[i]));
                    }
                }
            }

            HideExtraTextLayers(material);
            AssetDatabase.SaveAssets();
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

        private static LineRenderer CreateAdditiveLine(GameObject parent, string name, float width,
            string materialPath, Color color)
        {
            GameObject lineObject = new GameObject(name);
            lineObject.transform.SetParent(parent.transform, false);

            LineRenderer line = lineObject.AddComponent<LineRenderer>();
            line.useWorldSpace = true;
            line.positionCount = 0;
            line.startWidth = width;
            line.endWidth = width;
            line.numCapVertices = 4;
            line.numCornerVertices = 4;
            line.startColor = Color.white;
            line.endColor = Color.white;

            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                ?? Shader.Find("Universal Render Pipeline/Unlit");
            if (shader != null)
            {
                Material mat = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
                if (mat == null)
                {
                    mat = new Material(shader);
                    AssetDatabase.CreateAsset(mat, materialPath);
                }
                else
                {
                    mat.shader = shader;
                }

                mat.SetFloat("_Surface", 1f);
                mat.SetFloat("_Blend", 2f);
                mat.SetFloat("_ColorMode", 0f);
                mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
                mat.SetFloat("_ZWrite", 0f);
                mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
                mat.color = color;

                EditorUtility.SetDirty(mat);
                AssetDatabase.SaveAssets();
                line.sharedMaterial = mat;
            }

            return line;
        }

        private static void ConfigureVfx(WorkbenchVfx vfx, WorkbenchArea area)
        {
            SerializedObject vfxObject = new SerializedObject(vfx);
            SetReference(vfxObject, "area", area);
            SetReference(vfxObject, "particleMaterial", GetIngredientMaterial());
            Texture2D sparkTex = AssetDatabase.LoadAssetAtPath<Texture2D>(VfxFolder + "/VFX_WeldSpark.png")
                                 ?? AssetDatabase.LoadAssetAtPath<Texture2D>(VfxFolder + "/VFX_OrangeSpark.png");
            SetReference(vfxObject, "sparkTexture", sparkTex);
            SetReference(vfxObject, "burstTexture", AssetDatabase.LoadAssetAtPath<Texture2D>(VfxFolder + "/VFX_Burst.png"));
            SetReference(vfxObject, "smokeTexture", AssetDatabase.LoadAssetAtPath<Texture2D>(VfxFolder + "/VFX_Smoke.png"));
            vfxObject.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void ConfigureAudio(WorkbenchAudio audio)
        {
            SerializedObject audioObject = new SerializedObject(audio);
            SetReference(audioObject, "successClip", AssetDatabase.LoadAssetAtPath<AudioClip>(SfxFolder + "/SFX_Success.ogg"));
            SetReference(audioObject, "failureClip", AssetDatabase.LoadAssetAtPath<AudioClip>(SfxFolder + "/SFX_Failure.ogg"));
            SetReference(audioObject, "coinClip", AssetDatabase.LoadAssetAtPath<AudioClip>(SfxFolder + "/SFX_Coin.ogg"));
            SetReference(audioObject, "strokeTickClip", AssetDatabase.LoadAssetAtPath<AudioClip>(SfxFolder + "/SFX_StrokeSpark.ogg"));
            SetReference(audioObject, "purchaseClip", AssetDatabase.LoadAssetAtPath<AudioClip>(SfxFolder + "/SFX_Purchase.ogg"));
            SetReference(audioObject, "musicClip", AssetDatabase.LoadAssetAtPath<AudioClip>(MusicPath));
            audioObject.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>
        /// Чёткая векторная золотая рамка строго по внешнему контуру панели —
        /// без пикселизации и без наезда на текст.
        /// </summary>
        private static void AttachGoldenFrame(Transform parent, Vector3 localPos, Vector2 size)
        {
            LineRenderer frame = CreateLine(parent.gameObject, "GoldenFrame", 0.0045f, new Color(0.95f, 0.78f, 0.38f));
            frame.transform.localPosition = localPos;
            frame.useWorldSpace = false;
            frame.loop = true;
            frame.numCornerVertices = 4;
            frame.positionCount = 4;

            float hx = size.x * 0.5f;
            float hy = size.y * 0.5f;
            frame.SetPosition(0, new Vector3(-hx, -hy, 0f));
            frame.SetPosition(1, new Vector3(-hx, hy, 0f));
            frame.SetPosition(2, new Vector3(hx, hy, 0f));
            frame.SetPosition(3, new Vector3(hx, -hy, 0f));
        }

        private static Material GetOrCreateWoodMaterial()
        {
            ConfigureTextureImport(WoodColorTexPath, isNormal: false, maxSize: 512);

            // URP Unlit с тёплым дубовым тинтом и тайлингом 2x2 даёт чёткую
            // фактуру дерева в Passthrough без провала в глухую тёмно-серую тень.
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null) return null;

            Material mat = GetOrCreateMaterialAsset(WoodMaterialPath, shader);
            Texture2D colorTex = AssetDatabase.LoadAssetAtPath<Texture2D>(WoodColorTexPath);
            Color tint = new Color(0.76f, 0.60f, 0.44f, 1f);

            if (colorTex != null && mat.HasProperty("_BaseMap"))
            {
                mat.SetTexture("_BaseMap", colorTex);
                mat.SetTextureScale("_BaseMap", new Vector2(2f, 2f));
            }
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", tint);
            mat.color = tint;

            EditorUtility.SetDirty(mat);
            AssetDatabase.SaveAssets();
            return mat;
        }

        private static Material GetOrCreateParchmentMaterial()
        {
            ConfigureTextureImport(PaperColorTexPath, isNormal: false, maxSize: 512);

            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null) return null;

            Material mat = GetOrCreateMaterialAsset(ParchmentMaterialPath, shader);
            Texture2D paperTex = AssetDatabase.LoadAssetAtPath<Texture2D>(PaperColorTexPath);
            Color tint = new Color(0.94f, 0.88f, 0.75f, 1f);

            if (paperTex != null && mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", paperTex);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", tint);
            mat.color = tint;

            EditorUtility.SetDirty(mat);
            AssetDatabase.SaveAssets();
            return mat;
        }

        private static Material GetOrCreateBlueVortexMaterial()
        {
            Shader shader = Shader.Find("RuneWorkbench/BlueVortexPortal");
            if (shader == null)
            {
                Debug.LogWarning("Не найден шейдер RuneWorkbench/BlueVortexPortal — используется запасной материал портала");
                return null;
            }

            Material mat = GetOrCreateMaterialAsset(BlueVortexMaterialPath, shader);
            EditorUtility.SetDirty(mat);
            AssetDatabase.SaveAssets();
            return mat;
        }

        private static Material GetOrCreateRunicMatMaterial()
        {
            Shader shader = Shader.Find("RuneWorkbench/RunicWorkbenchMat");
            if (shader == null)
            {
                Debug.LogWarning("Не найден шейдер RuneWorkbench/RunicWorkbenchMat");
                return null;
            }

            Material mat = GetOrCreateMaterialAsset(RunicMatMaterialPath, shader);
            EditorUtility.SetDirty(mat);
            AssetDatabase.SaveAssets();
            return mat;
        }

        private static Material GetOrCreateMaterialAsset(string path, Shader shader)
        {
            if (!AssetDatabase.IsValidFolder(TextMaterialFolder))
            {
                AssetDatabase.CreateFolder("Assets/_Project/Art", "Materials");
            }

            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            else
            {
                mat.shader = shader;
            }

            return mat;
        }

        private static void ConfigureTextureImport(string path, bool isNormal, int maxSize)
        {
            TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) return;

            bool dirty = false;
            if (importer.maxTextureSize != maxSize)
            {
                importer.maxTextureSize = maxSize;
                dirty = true;
            }

            TextureImporterType targetType = isNormal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            if (importer.textureType != targetType)
            {
                importer.textureType = targetType;
                dirty = true;
            }

            if (dirty)
            {
                importer.SaveAndReimport();
            }
        }

        private static void AttachDecorProp(Transform parent, string name, string fbxPath, string matPath,
            Vector3 localPos, Quaternion localRot, float targetMaxDimension)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            if (prefab == null) return;

            GameObject holder = new GameObject(name);
            holder.transform.SetParent(parent, false);
            holder.transform.localPosition = localPos;
            holder.transform.localRotation = localRot;

            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, holder.transform);
            PrefabUtility.UnpackPrefabInstance(instance, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            instance.transform.localPosition = Vector3.zero;
            instance.transform.localRotation = Quaternion.identity;
            instance.transform.localScale = Vector3.one;

            foreach (Collider col in instance.GetComponentsInChildren<Collider>(true))
            {
                Object.DestroyImmediate(col);
            }

            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            Renderer[] renderers = instance.GetComponentsInChildren<Renderer>(true);
            Bounds bounds = new Bounds(Vector3.zero, Vector3.zero);
            bool hasBounds = false;

            for (int i = 0; i < renderers.Length; i++)
            {
                if (mat != null)
                {
                    renderers[i].sharedMaterial = mat;
                }

                if (!hasBounds)
                {
                    bounds = renderers[i].bounds;
                    hasBounds = true;
                }
                else
                {
                    bounds.Encapsulate(renderers[i].bounds);
                }
            }

            if (hasBounds)
            {
                float maxDim = Mathf.Max(bounds.size.x, Mathf.Max(bounds.size.y, bounds.size.z));
                if (maxDim > 0.0001f)
                {
                    float scale = targetMaxDimension / maxDim;
                    instance.transform.localScale = Vector3.one * scale;
                    // Центрируем модель по базе (нижний край сидит на опорной точке)
                    Vector3 localCenter = holder.transform.InverseTransformPoint(bounds.center);
                    instance.transform.localPosition = new Vector3(-localCenter.x * scale, -(localCenter.y - bounds.extents.y) * scale, -localCenter.z * scale);
                }
            }
        }

        /// <summary>
        /// Круглый светящийся аддитивный вихрь для портала сдачи на основе CC0-спрайта Kenney.
        /// </summary>
        private static Material GetOrCreatePortalSwirlMaterial()
        {
            Texture2D swirlTex = AssetDatabase.LoadAssetAtPath<Texture2D>(PortalSwirlTexturePath);
            if (swirlTex == null)
            {
                return null;
            }

            Material mat = AssetDatabase.LoadAssetAtPath<Material>(PortalSwirlMaterialPath);
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Transparent");
            if (shader == null)
            {
                return null;
            }

            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, PortalSwirlMaterialPath);
            }
            else
            {
                mat.shader = shader;
            }

            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", 2f);
            mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
            mat.SetFloat("_ZWrite", 0f);
            mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");

            Color swirlColor = new Color(0.35f, 0.88f, 1f, 0.95f);
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", swirlTex);
            if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", swirlTex);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", swirlColor);
            mat.color = swirlColor;

            EditorUtility.SetDirty(mat);
            AssetDatabase.SaveAssets();
            return mat;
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
            light.intensity = 1.05f;
            light.shadows = LightShadows.None;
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
