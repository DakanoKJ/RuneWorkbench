using System.Collections;
using System.Collections.Generic;
using RuneWorkbench.Core;
using RuneWorkbench.Core.Data;
using RuneWorkbench.Core.Orders;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace RuneWorkbench.MR
{
    /// <summary>
    /// Симулятор смешанной реальности для тестирования в Unity Editor без VR-шлема.
    /// Позволяет свободно осматривать сцену мышью (ПКМ), перемещаться (WASD),
    /// размещать стол щипками мыши (ЛКМ), нажимать кнопки верстака и чертить руны.
    /// Также предоставляет экранные кнопки для мгновенной 1-клик проверки геймплея.
    ///
    /// На самом Quest шлеме компонент отключает себя при старте и не тратит ресурсы.
    /// </summary>
    public sealed class EditorMrSimulator : MonoBehaviour
    {
        [SerializeField] private HandTips hands;
        [SerializeField] private WorkbenchSetup setup;
        [SerializeField] private Transform head;
        [SerializeField] private WorkbenchArea area;
        [SerializeField] private TableStrokeInput strokeInput;
        [SerializeField] private GameSession session;
        [SerializeField] private MrGameBridge bridge;

        [Header("Настройки управления")]
        [SerializeField] private float moveSpeed = 1.2f;
        [SerializeField] private float mouseSensitivity = 2.5f;

        private Transform _simulatedTip;
        private GameObject _dummyDesk;
        private GameObject _dummyFloor;
        private float _yaw;
        private float _pitch = 20f;
        private bool _isDrawingAutomatedRune;

        private void Awake()
        {
            if (!Application.isEditor)
            {
                enabled = false;
            }
        }

        private void Start()
        {
            if (!Application.isEditor)
            {
                return;
            }

            EnsureHeadPosition();
            EnsureDummyEnvironment();
            EnsureSimulatedTip();
        }

        private void EnsureHeadPosition()
        {
            if (head == null)
            {
                Camera cam = Camera.main;
                if (cam != null)
                {
                    head = cam.transform;
                }
            }

            if (head != null && head.position.sqrMagnitude < 0.01f)
            {
                // Положение сидящего за столом человека: глаза на высоте 1.35м, чуть от стола
                head.position = new Vector3(0f, 1.35f, -0.45f);
                head.rotation = Quaternion.Euler(_pitch, 0f, 0f);
            }
        }

        private void EnsureDummyEnvironment()
        {
            RoomSurfaces roomSurfaces = FindAnyObjectByType<RoomSurfaces>();
            bool hasRealRoom = roomSurfaces != null && roomSurfaces.IsReady && roomSurfaces.HasTable;

            if (!hasRealRoom && _dummyDesk == null)
            {
                _dummyDesk = GameObject.CreatePrimitive(PrimitiveType.Cube);
                _dummyDesk.name = "Editor_Simulated_Desk";
                _dummyDesk.transform.position = new Vector3(0f, 0.73f, 0.45f);
                _dummyDesk.transform.localScale = new Vector3(1.3f, 0.04f, 0.75f);
                Material deskMat = new Material(Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color"));
                deskMat.color = new Color(0.22f, 0.22f, 0.25f);
                _dummyDesk.GetComponent<Renderer>().sharedMaterial = deskMat;

                _dummyFloor = GameObject.CreatePrimitive(PrimitiveType.Plane);
                _dummyFloor.name = "Editor_Simulated_Floor";
                _dummyFloor.transform.position = Vector3.zero;
                _dummyFloor.transform.localScale = Vector3.one * 2f;
                Destroy(_dummyFloor.GetComponent<Collider>());
                Material floorMat = new Material(Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color"));
                floorMat.color = new Color(0.12f, 0.12f, 0.14f);
                _dummyFloor.GetComponent<Renderer>().sharedMaterial = floorMat;
            }
        }

        private void EnsureSimulatedTip()
        {
            if (_simulatedTip == null)
            {
                GameObject tipObj = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                tipObj.name = "Editor_Simulated_Fingertip";
                Destroy(tipObj.GetComponent<Collider>());
                tipObj.transform.localScale = Vector3.one * 0.022f;

                Material tipMat = new Material(Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color"));
                tipMat.color = new Color(0.3f, 0.9f, 1f, 0.8f);
                tipObj.GetComponent<Renderer>().sharedMaterial = tipMat;

                _simulatedTip = tipObj.transform;
            }
        }

        private void Update()
        {
            if (!Application.isEditor)
            {
                return;
            }

            UpdateCameraMovement();
            UpdateSimulatedHand();
        }

        private void UpdateCameraMovement()
        {
            if (head == null)
            {
                return;
            }

            Vector3 move = Vector3.zero;
#if ENABLE_INPUT_SYSTEM
            Mouse mouse = Mouse.current;
            Keyboard kb = Keyboard.current;

            if (mouse != null && mouse.rightButton.isPressed)
            {
                Vector2 delta = mouse.delta.ReadValue();
                _yaw += delta.x * mouseSensitivity * 0.1f;
                _pitch -= delta.y * mouseSensitivity * 0.1f;
                _pitch = Mathf.Clamp(_pitch, -85f, 85f);
                head.rotation = Quaternion.Euler(_pitch, _yaw, 0f);
            }

            if (kb != null)
            {
                if (kb.wKey.isPressed) move += head.forward;
                if (kb.sKey.isPressed) move -= head.forward;
                if (kb.aKey.isPressed) move -= head.right;
                if (kb.dKey.isPressed) move += head.right;
                if (kb.qKey.isPressed) move += Vector3.down;
                if (kb.eKey.isPressed) move += Vector3.up;
            }
#else
            // Обзор камерой при зажатой правой кнопке мыши
            if (Input.GetMouseButton(1))
            {
                _yaw += Input.GetAxis("Mouse X") * mouseSensitivity;
                _pitch -= Input.GetAxis("Mouse Y") * mouseSensitivity;
                _pitch = Mathf.Clamp(_pitch, -85f, 85f);
                head.rotation = Quaternion.Euler(_pitch, _yaw, 0f);
            }

            // Перемещение WASD
            if (Input.GetKey(KeyCode.W)) move += head.forward;
            if (Input.GetKey(KeyCode.S)) move -= head.forward;
            if (Input.GetKey(KeyCode.A)) move -= head.right;
            if (Input.GetKey(KeyCode.D)) move += head.right;
            if (Input.GetKey(KeyCode.Q)) move += Vector3.down;
            if (Input.GetKey(KeyCode.E)) move += Vector3.up;
#endif

            if (move.sqrMagnitude > 0.001f)
            {
                head.position += move.normalized * (moveSpeed * Time.deltaTime);
            }
        }

        private void UpdateSimulatedHand()
        {
            if (_simulatedTip == null || hands == null)
            {
                return;
            }

            if (_isDrawingAutomatedRune)
            {
                return;
            }

            Camera cam = Camera.main;
            if (cam == null)
            {
                return;
            }

#if ENABLE_INPUT_SYSTEM
            Mouse mouse = Mouse.current;
            Keyboard kb = Keyboard.current;
            Vector3 mousePosition = mouse != null ? (Vector3)mouse.position.ReadValue() : Vector3.zero;
            bool isPinching = (mouse != null && mouse.leftButton.isPressed) || (kb != null && kb.spaceKey.isPressed);
            bool isRightHand = kb == null || !kb.leftShiftKey.isPressed;
#else
            Vector3 mousePosition = Input.mousePosition;
            bool isPinching = Input.GetMouseButton(0) || Input.GetKey(KeyCode.Space);
            bool isRightHand = !Input.GetKey(KeyCode.LeftShift);
#endif

            Ray ray = cam.ScreenPointToRay(mousePosition);
            Vector3 tipPos;

            // Если верстак уже размечен, палец симулятора строго скользит по плоскости верстака.
            // Это обеспечивает 100% стабильность черчения рун и исключает ложные срабатывания.
            if (area != null && area.IsDefined)
            {
                Plane tablePlane = new Plane(area.transform.up, area.transform.position);
                if (tablePlane.Raycast(ray, out float enter) && enter > 0f && enter < 3f)
                {
                    tipPos = ray.GetPoint(enter) + area.transform.up * 0.005f;
                }
                else
                {
                    tipPos = ray.GetPoint(0.55f);
                }
            }
            else
            {
                int layerMask = ~LayerMask.GetMask("Ignore Raycast");
                if (Physics.Raycast(ray, out RaycastHit hit, 5f, layerMask, QueryTriggerInteraction.Ignore))
                {
                    tipPos = hit.point + hit.normal * 0.005f;
                }
                else
                {
                    // Если верстак ещё не размечен и луч не попал в коллайдер,
                    // проецируем на плоскость стандартного стола Y = 0.75м в пределах нормальной досягаемости (< 3м),
                    // чтобы ручная разметка никогда не оказывалась высоко в воздухе и не улетала вдаль!
                    Plane deskPlane = new Plane(Vector3.up, new Vector3(0f, 0.75f, 0f));
                    if (deskPlane.Raycast(ray, out float enter) && enter > 0f && enter < 3f)
                    {
                        tipPos = ray.GetPoint(enter);
                    }
                    else
                    {
                        tipPos = ray.GetPoint(0.55f);
                    }
                }
            }

            _simulatedTip.position = tipPos;

            // Визуализация щипка цветом кончика пальца (жёлто-оранжевый при щипке, голубой при наведении)
            Renderer rend = _simulatedTip.GetComponent<Renderer>();
            if (rend != null && rend.sharedMaterial != null)
            {
                rend.sharedMaterial.color = isPinching
                    ? new Color(1f, 0.75f, 0.2f, 1f)
                    : new Color(0.3f, 0.9f, 1f, 0.8f);
            }

#if UNITY_EDITOR
            hands.SetSimulatedTip(_simulatedTip, isPinching, isRightHand);
#endif
        }

        private void OnGUI()
        {
            if (!Application.isEditor)
            {
                return;
            }

            GUILayout.BeginArea(new Rect(12f, 12f, 300f, 360f), "MR Симулятор (без VR)", GUI.skin.window);

            GUILayout.Label("Управление в редакторе:\n• ПКМ + Мышь: обзор головой\n• W, A, S, D, Q, E: полёт камеры\n• ЛКМ: щипок пальцем / черчение");

            GUILayout.Space(8f);

            if (setup != null)
            {
                if (!setup.IsReady)
                {
                    if (GUILayout.Button("Авторазметка стола (1 клик)", GUILayout.Height(32f)))
                    {
#if UNITY_EDITOR
                        setup.SetupMockTable(new Vector3(-0.4f, 0.75f, 0.25f), new Vector3(0.4f, 0.75f, 0.25f));
#endif
                    }
                }
                else
                {
                    GUILayout.Label("✓ Верстак настроен и готов!", GUI.skin.box);

                    GUILayout.Space(4f);
                    GUILayout.BeginHorizontal();
                    if (GUILayout.Button("Купить для заказа", GUILayout.Height(28f)))
                    {
                        BuyMissingForCurrentOrder();
                    }
                    if (GUILayout.Button("Сдать артефакт", GUILayout.Height(28f)))
                    {
                        DeliverFirstArtifact();
                    }
                    GUILayout.EndHorizontal();

                    GUILayout.Space(6f);
                    GUILayout.Label("Авточерчение эталонных рун:");

                    GUILayout.BeginHorizontal();
                    if (GUILayout.Button("Соулу (○)"))
                    {
                        DrawMockShape(0); // Circle / Sowilo
                    }
                    if (GUILayout.Button("Кеназ (<)"))
                    {
                        DrawMockShape(1); // Corner / Kenaz
                    }
                    if (GUILayout.Button("Турисаз (△)"))
                    {
                        DrawMockShape(2); // Triangle / Thurisaz
                    }
                    GUILayout.EndHorizontal();
                }
            }

            GUILayout.EndArea();
        }

        private void BuyMissingForCurrentOrder()
        {
            if (session == null) session = FindAnyObjectByType<GameSession>();
            if (bridge == null) bridge = FindAnyObjectByType<MrGameBridge>();

            if (session == null || !session.IsConfigured || bridge == null)
            {
                return;
            }

            ActiveOrder order = session.Orders.Current;
            if (order == null || order.Recipe == null)
            {
                return;
            }

            Dictionary<IngredientData, int> existing = new Dictionary<IngredientData, int>();
            IReadOnlyList<IngredientData> onWorkbench = bridge.Workbench;
            for (int i = 0; i < onWorkbench.Count; i++)
            {
                IngredientData item = onWorkbench[i];
                if (item == null) continue;
                existing.TryGetValue(item, out int count);
                existing[item] = count + 1;
            }

            List<IngredientRequirement> requirements = order.Recipe.ingredients;
            for (int i = 0; i < requirements.Count; i++)
            {
                IngredientRequirement req = requirements[i];
                if (req.ingredient == null) continue;

                existing.TryGetValue(req.ingredient, out int have);
                int missing = req.count - have;
                for (int k = 0; k < missing; k++)
                {
                    if (!bridge.TryBuy(req.ingredient))
                    {
                        break;
                    }
                }
            }
        }

        private void DeliverFirstArtifact()
        {
            if (CraftedArtifact.ActiveArtifacts.Count == 0)
            {
                return;
            }

            DeliveryPortal portal = FindAnyObjectByType<DeliveryPortal>();
            if (portal == null)
            {
                return;
            }

            CraftedArtifact artifact = CraftedArtifact.ActiveArtifacts[0];
            if (artifact != null && !artifact.IsBeingDelivered)
            {
                artifact.transform.position = portal.transform.position + portal.transform.up * 0.12f;
            }
        }

        private void DrawMockShape(int shapeIndex)
        {
            if (area == null || !area.IsDefined || _isDrawingAutomatedRune)
            {
                return;
            }

            StartCoroutine(RoutineDrawShape(shapeIndex));
        }

        private IEnumerator RoutineDrawShape(int shapeIndex)
        {
            _isDrawingAutomatedRune = true;

            Transform zone = area.transform;
            Vector3 center = zone.position + zone.forward * 0.15f;
            float radius = 0.08f;

            List<Vector3> points = new List<Vector3>();

            if (shapeIndex == 0) // Circle / Sowilo
            {
                for (int i = 0; i <= 36; i++)
                {
                    float angle = (i / 36f) * Mathf.PI * 2f;
                    Vector3 local = new Vector3(Mathf.Cos(angle) * radius, 0.005f, Mathf.Sin(angle) * radius);
                    points.Add(center + zone.TransformDirection(local));
                }
            }
            else if (shapeIndex == 1) // Kenaz (< — ровный угол 90°, интерполяция ≥ 8 точек)
            {
                Vector3 a = center + zone.TransformDirection(new Vector3(0f, 0.005f, radius));
                Vector3 b = center + zone.TransformDirection(new Vector3(-radius, 0.005f, 0f));
                Vector3 c = center + zone.TransformDirection(new Vector3(0f, 0.005f, -radius));
                AddSegment(points, a, b, 10);
                AddSegment(points, b, c, 10);
            }
            else // Thurisaz (Triangle — интерполяция ≥ 8 точек)
            {
                Vector3 a = center + zone.TransformDirection(new Vector3(-radius, 0.005f, -radius));
                Vector3 b = center + zone.TransformDirection(new Vector3(radius, 0.005f, -radius));
                Vector3 c = center + zone.TransformDirection(new Vector3(0f, 0.005f, radius));
                AddSegment(points, a, b, 8);
                AddSegment(points, b, c, 8);
                AddSegment(points, c, a, 8);
            }

            // Имитируем плавный щипок и рисование по столу
            for (int i = 0; i < points.Count; i++)
            {
                _simulatedTip.position = points[i];
#if UNITY_EDITOR
                hands.SetSimulatedTip(_simulatedTip, isPinching: true, isRightHand: true);
#endif
                yield return new WaitForSeconds(0.015f);
            }

            // Отпускаем щипок для завершения руны
#if UNITY_EDITOR
            hands.SetSimulatedTip(_simulatedTip, isPinching: false, isRightHand: true);
#endif
            yield return new WaitForSeconds(0.05f);

            _isDrawingAutomatedRune = false;
        }

        private static void AddSegment(List<Vector3> points, Vector3 from, Vector3 to, int steps)
        {
            int start = points.Count == 0 ? 0 : 1;
            for (int i = start; i <= steps; i++)
            {
                points.Add(Vector3.Lerp(from, to, i / (float)steps));
            }
        }

        private void OnDestroy()
        {
            if (_dummyDesk != null) Destroy(_dummyDesk);
            if (_dummyFloor != null) Destroy(_dummyFloor);
            if (_simulatedTip != null) Destroy(_simulatedTip.gameObject);
        }
    }
}
