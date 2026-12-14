using RuneWorkbench.Core;
using TMPro;
using UnityEngine;

namespace RuneWorkbench.MR
{
    /// <summary>
    /// Перед началом игры определяет, где верстак.
    ///
    /// Если MRUK знает стол из Space Setup, игроку предлагается играть за
    /// ним. Иначе (или если игрок отказался) он размечает зону сам: делает
    /// щипок на двух углах ближнего края стола. Глубина зоны фиксированная —
    /// двух отметок хватает, чтобы задать высоту, поворот и ширину.
    ///
    /// Отметка — именно щипок, а не неподвижный палец: рука, спокойно
    /// лежащая на столе, иначе сама размечала бы углы.
    ///
    /// Только когда зона готова, стартует сессия и открывается лавка.
    /// Кнопка «Переставить стол» возвращает к выбору стола посреди игры:
    /// заказ на это время ставится на паузу, а собранное остаётся при игроке.
    /// </summary>
    public sealed class WorkbenchSetup : MonoBehaviour
    {
        private enum Stage
        {
            WaitingForRoom,
            OfferingTable,
            MarkingFirstCorner,
            MarkingSecondCorner,
            Ready
        }

        [SerializeField] private RoomSurfaces room;
        [SerializeField] private HandTips hands;
        [SerializeField] private WorkbenchArea area;
        [SerializeField] private GameSession session;
        [SerializeField] private TableStrokeInput strokeInput;

        [Tooltip("Центральный глаз рига: от него размещается подсказка")]
        [SerializeField] private Transform head;

        [Header("Подсказки и кнопки")]
        [SerializeField] private TMP_Text prompt;
        [SerializeField] private FingerButton acceptTableButton;
        [SerializeField] private FingerButton markManuallyButton;

        [Tooltip("Висит у верстака во время игры и запускает разметку заново")]
        [SerializeField] private FingerButton remarkButton;

        [Tooltip("Отметки поставленных углов")]
        [SerializeField] private Transform firstCornerMarker;
        [SerializeField] private Transform secondCornerMarker;

        [Tooltip("Растёт на кончике пальца, пока держится щипок")]
        [SerializeField] private Transform holdIndicator;

        [Tooltip("Магический луч от первого угла к пальцу во время ручной разметки")]
        [SerializeField] private LineRenderer markingBeam;

        [Header("Ожидание комнаты")]
        [Tooltip("Сколько ждать стол от MRUK, прежде чем перейти к ручной разметке, секунды. " +
                 "Через Link комната может не прийти вовсе")]
        [SerializeField] private float roomWaitTime = 4f;

        [Header("Разметка")]
        [Tooltip("Сколько держать щипок, чтобы угол отметился, секунды. " +
                 "Отсекает мгновенные ложные щипки трекинга")]
        [SerializeField] private float pinchHoldTime = 0.45f;

        [SerializeField] private float minEdgeLength = 0.25f;
        [SerializeField] private float maxEdgeLength = 3f;

        [Tooltip("Углы на разной высоте — значит, один из них не на столе")]
        [SerializeField] private float maxHeightDifference = 0.10f;

        [Tooltip("Минимальная высота стола от пола, метры")]
        [SerializeField] private float minTableHeight = 0.50f;

        [Tooltip("Максимальная высота стола от пола, метры")]
        [SerializeField] private float maxTableHeight = 0.95f;

        [Tooltip("Стол должен быть ниже головы как минимум на это расстояние, метры")]
        [SerializeField] private float minHeadClearance = 0.20f;

        [Tooltip("Глубина зоны от ближнего края, метры")]
        [SerializeField] private float areaDepth = 0.4f;

        [Tooltip("Кончик пальца чуть выше столешницы: кость — в подушечке, а не на коже")]
        [SerializeField] private float fingertipThickness = 0.025f;

        [Header("Перестановка стола")]
        [Tooltip("Задержка перед активацией кнопки перестановки стола, секунды. " +
                 "Предотвращает случайное нажатие сразу после разметки стола")]
        [SerializeField] private float remarkCooldownTime = 2.5f;

        [Header("Размещение подсказки")]
        [SerializeField] private float promptDistance = 1f;
        [SerializeField] private float promptBelowEyes = 0.15f;
        [SerializeField] private float promptFollowSpeed = 3f;

        private Stage _stage;
        private float _stageTime;

        /// <summary>Готов ли верстак к игре (разметка или выбор стола завершены).</summary>
        public bool IsReady => _stage == Stage.Ready;

#if UNITY_EDITOR
        /// <summary>
        /// Позволяет симулятору в редакторе или тестам мгновенно настроить верстак по двум углам.
        /// Проходит через полную валидацию высоты и геометрии стола.
        /// </summary>
        public void SetupMockTable(Vector3 corner1, Vector3 corner2)
        {
            EnterStage(Stage.MarkingFirstCorner, "");
            HandleCornerMarked(corner1);
            HandleCornerMarked(corner2);
        }
#endif

        private Vector3 _pinchStart;
        private float _pinchHeld;
        private bool _awaitingRelease;
        private Vector3 _firstCorner;
        private bool _promptPlaced;
        private bool _sessionStarted;

        private void OnEnable()
        {
            if (room != null)
            {
                room.RoomReady += HandleRoomReady;
            }

            if (acceptTableButton != null)
            {
                acceptTableButton.Pressed += HandleAcceptTable;
            }

            if (markManuallyButton != null)
            {
                markManuallyButton.Pressed += HandleMarkManually;
            }

            if (remarkButton != null)
            {
                remarkButton.Pressed += HandleRemark;
            }
        }

        private void OnDisable()
        {
            if (room != null)
            {
                room.RoomReady -= HandleRoomReady;
            }

            if (acceptTableButton != null)
            {
                acceptTableButton.Pressed -= HandleAcceptTable;
            }

            if (markManuallyButton != null)
            {
                markManuallyButton.Pressed -= HandleMarkManually;
            }

            if (remarkButton != null)
            {
                remarkButton.Pressed -= HandleRemark;
            }
        }

        private void HandleRoomReady()
        {
            if (_stage == Stage.WaitingForRoom)
            {
                ChooseTable();
            }
        }

        private void Start()
        {
            SetActive(firstCornerMarker, false);
            SetActive(secondCornerMarker, false);
            SetActive(holdIndicator, false);
            HideMarkingBeam();
            SetActive(RemarkTransform(), false);
            ShowButtons(false);
            EnterStage(Stage.WaitingForRoom, "Ищем стол…");
        }

        private void Update()
        {
            _stageTime += Time.deltaTime;

            if (firstCornerMarker != null && firstCornerMarker.gameObject.activeSelf)
            {
                firstCornerMarker.Rotate(Vector3.up, 90f * Time.deltaTime, Space.World);
            }

            if (secondCornerMarker != null && secondCornerMarker.gameObject.activeSelf)
            {
                secondCornerMarker.Rotate(Vector3.up, -90f * Time.deltaTime, Space.World);
            }

            switch (_stage)
            {
                case Stage.WaitingForRoom:
                    UpdateWaitingForRoom();
                    break;
                case Stage.MarkingFirstCorner:
                case Stage.MarkingSecondCorner:
                    UpdateMarking();
                    UpdateMarkingBeam();
                    break;
            }
        }

        private void LateUpdate()
        {
            FollowHead();
        }

        private void UpdateWaitingForRoom()
        {
            bool roomLoaded = room != null && room.IsReady;
            if (!roomLoaded && _stageTime < roomWaitTime)
            {
                return;
            }

            ChooseTable();
        }

        /// <summary>Стол из MRUK, если он есть, иначе — ручная разметка.</summary>
        private void ChooseTable()
        {
            if (room != null && room.IsReady && room.HasTable)
            {
                OfferTable();
            }
            else
            {
                StartMarking();
            }
        }

        // ---------- Стол из MRUK ----------

        private void OfferTable()
        {
            Pose pose;
            Vector2 size;
            if (!room.TryGetTableArea(HeadPosition(), out pose, out size))
            {
                StartMarking();
                return;
            }

            // Зона сразу показывается контуром: игрок видит, о каком столе речь.
            area.Define(pose, size);
            PlaceButtonsAtNearEdge();
            ShowButtons(true);
            EnterStage(Stage.OfferingTable, "Играть за этим столом?\nЗадержите палец на кнопке");
        }

        private void HandleAcceptTable()
        {
            if (_stage == Stage.OfferingTable)
            {
                Finish();
            }
        }

        private void HandleMarkManually()
        {
            if (_stage == Stage.OfferingTable)
            {
                area.Clear();
                StartMarking();
            }
        }

        /// <summary>Кнопки висят над ближним краем зоны, слева «да», справа «разметить».</summary>
        private void PlaceButtonsAtNearEdge()
        {
            Transform zone = area.transform;
            Vector3 nearEdge = zone.TransformPoint(new Vector3(0f, 0.15f, -area.Size.y * 0.5f));

            if (acceptTableButton != null)
            {
                acceptTableButton.transform.SetPositionAndRotation(nearEdge - zone.right * 0.1f, zone.rotation);
            }

            if (markManuallyButton != null)
            {
                markManuallyButton.transform.SetPositionAndRotation(nearEdge + zone.right * 0.1f, zone.rotation);
            }
        }

        // ---------- Ручная разметка ----------

        private void StartMarking()
        {
            ShowButtons(false);
            HideMarkers();
            ResetHold();
            _awaitingRelease = true;
            EnterStage(Stage.MarkingFirstCorner,
                "Удерживайте щипок на первом углу стола");
        }

        private void UpdateMarking()
        {
            Vector3 tip = Vector3.zero;
            bool pinching = hands != null && hands.TryGetPinch(out tip);

            if (!pinching)
            {
                // Следующий угол — только новым щипком, а не тем же самым.
                _awaitingRelease = false;
                ResetHold();
                return;
            }

            if (_awaitingRelease)
            {
                return;
            }

            // Пока держится щипок, обновляем накопление времени и показываем
            // индикатор прогресса прямо на кончике пальцев игрока в реальном времени.
            _pinchHeld += Time.deltaTime;
            ShowHoldProgress(tip, _pinchHeld / pinchHoldTime);

            if (_pinchHeld >= pinchHoldTime)
            {
                // Фиксируем угол строго в той точке, где щипок завершился на столе,
                // а не в воздухе при начальном смыкании пальцев.
                Vector3 corner = tip;
                ResetHold();
                _awaitingRelease = true;
                HandleCornerMarked(corner);
            }
        }

        private void HandleCornerMarked(Vector3 corner)
        {
            if (_stage != Stage.MarkingFirstCorner && _stage != Stage.MarkingSecondCorner)
            {
                return;
            }

            // Если под щипком есть физический коллайдер (столешница симулятора или меш стола),
            // привязываем высоту угла строго к поверхности
            if (Physics.Raycast(corner + Vector3.up * 0.15f, Vector3.down, out RaycastHit surfaceHit, 0.40f,
                ~LayerMask.GetMask("Ignore Raycast"), QueryTriggerInteraction.Ignore))
            {
                corner.y = surfaceHit.point.y;
            }

            if (!ValidateCornerHeight(corner, out string heightError))
            {
                EnterStage(_stage, heightError);
                return;
            }

            if (_stage == Stage.MarkingFirstCorner)
            {
                _firstCorner = corner;
                PlaceMarker(firstCornerMarker, corner);
                EnterStage(Stage.MarkingSecondCorner,
                    "Отлично! Теперь удерживайте щипок на противоположном или правом углу");
                return;
            }

            string problem = ValidateEdge(_firstCorner, corner);
            if (problem != null)
            {
                SetActive(secondCornerMarker, false);
                EnterStage(Stage.MarkingSecondCorner, problem + "\nСделайте щипок ещё раз");
                return;
            }

            PlaceMarker(secondCornerMarker, corner);
            DefineAreaFromEdge(_firstCorner, corner);
            Finish();
        }

        private bool ValidateCornerHeight(Vector3 corner, out string error)
        {
            if (head != null && head.position.y > 0.5f && corner.y > head.position.y - minHeadClearance)
            {
                error = "Рука слишком высоко в воздухе!\nОпустите щипок на поверхность стола";
                return false;
            }

            if (corner.y < minTableHeight)
            {
                error = "Слишком близко к полу!\nОтметьте угол на поверхности стола";
                return false;
            }

            if (corner.y > maxTableHeight)
            {
                error = "Слишком высоко!\nОтметьте угол на поверхности стола";
                return false;
            }

            error = null;
            return true;
        }

        private string ValidateEdge(Vector3 first, Vector3 second)
        {
            Vector3 edge = second - first;
            if (Mathf.Abs(edge.y) > maxHeightDifference)
            {
                return "Углы на разной высоте";
            }

            edge.y = 0f;
            float length = edge.magnitude;
            if (length < minEdgeLength)
            {
                return "Углы слишком близко друг к другу";
            }

            if (length > maxEdgeLength)
            {
                return "Углы слишком далеко друг от друга";
            }

            return null;
        }

        /// <summary>
        /// Зона ложится на столешницу строго по отметкам щипков.
        /// Направление вглубь стола определяется по взгляду игрока (head.forward),
        /// что исключает выворачивание зоны назад при наклоне корпуса над столом.
        /// Если игрок разметил диагональные углы (как в Meta Quest Room Setup),
        /// зона автоматически вписывается в прямоугольник между ними.
        /// </summary>
        private void DefineAreaFromEdge(Vector3 first, Vector3 second)
        {
            Vector3 edge = second - first;
            edge.y = 0f;

            float avgY = (first.y + second.y) * 0.5f - fingertipThickness;

            // Если MRUK обнаружил реальный стол в комнате и игрок размечает поверхность рядом с ним,
            // привязываем высоту строго к плоскости физического стола MRUK.
            if (room != null && room.HasTable)
            {
                float roomTableY = room.Table.transform.position.y;
                if (Mathf.Abs(avgY - roomTableY) < 0.20f)
                {
                    avgY = roomTableY;
                }
            }

            first.y = avgY;
            second.y = avgY;

            // Направление взгляда игрока в горизонтальной плоскости —
            // игрок ВСЕГДА смотрит на стол при разметке, даже если нависает над ним.
            Vector3 playerForward = head != null
                ? Vector3.ProjectOnPlane(head.forward, Vector3.up).normalized
                : Vector3.forward;

            if (playerForward.sqrMagnitude < 0.01f)
            {
                playerForward = Vector3.forward;
            }

            Vector3 playerRight = Vector3.Cross(Vector3.up, playerForward);

            float lateralDist = Vector3.Dot(edge, playerRight);
            float forwardDist = Vector3.Dot(edge, playerForward);

            // Если игрок разметил два угла по диагонали (например, левый-ближний и правый-дальний,
            // как в стандартном Meta Quest Room Setup), глубина между точками существенна (>= 30 см):
            if (Mathf.Abs(forwardDist) >= 0.30f && Mathf.Abs(lateralDist) >= 0.25f)
            {
                Vector3 center = (first + second) * 0.5f;
                float width = Mathf.Clamp(Mathf.Abs(lateralDist), minEdgeLength, maxEdgeLength);
                float depth = Mathf.Clamp(Mathf.Abs(forwardDist), 0.25f, 0.85f);

                Pose pose = new Pose(center, Quaternion.LookRotation(playerForward, Vector3.up));
                area.Define(pose, new Vector2(width, depth));
            }
            else
            {
                // Стандартный сценарий: два угла вдоль ближнего края столешницы.
                // Вектор вглубь стола строго перпендикулярен краю и направлен ОТ игрока:
                Vector3 depthAxis = Vector3.Cross(edge.normalized, Vector3.up);
                if (Vector3.Dot(depthAxis, playerForward) < 0f)
                {
                    depthAxis = -depthAxis;
                }

                Vector3 middle = (first + second) * 0.5f;
                Vector3 center = middle + depthAxis * (areaDepth * 0.5f);
                float width = Mathf.Clamp(edge.magnitude, minEdgeLength, maxEdgeLength);

                Pose pose = new Pose(center, Quaternion.LookRotation(depthAxis, Vector3.up));
                area.Define(pose, new Vector2(width, areaDepth));
            }
        }

        // ---------- Завершение ----------

        private void Finish()
        {
            ShowButtons(false);
            SetActive(holdIndicator, false);
            ResetHold();
            _awaitingRelease = true;
            EnterStage(Stage.Ready, "Верстак готов!");

            // Метки углов остаются видимыми пару секунд, подтверждая точное совпадение со щипками
            CancelInvoke(nameof(HideMarkers));
            Invoke(nameof(HideMarkers), 2.5f);

            // Подсказка ещё пару секунд висит, потом исчезает.
            Invoke(nameof(HidePrompt), 2f);

            // Кнопка перестановки активируется с задержкой, чтобы руки успели освободиться
            CancelInvoke(nameof(EnableRemarkButton));
            Invoke(nameof(EnableRemarkButton), remarkCooldownTime);

            if (session == null)
            {
                return;
            }

            if (_sessionStarted)
            {
                session.IsPaused = false;
            }
            else
            {
                _sessionStarted = true;
                session.Begin();
            }
        }

        private void HideMarkers()
        {
            SetActive(firstCornerMarker, false);
            SetActive(secondCornerMarker, false);
        }

        private void EnableRemarkButton()
        {
            if (_stage == Stage.Ready)
            {
                PlaceRemarkButton();
                SetActive(RemarkTransform(), true);
            }
        }

        /// <summary>Публичный запуск перестановки стола (например, с панели управления MrControlPanel).</summary>
        public void TriggerRemark()
        {
            HandleRemark();
        }

        /// <summary>
        /// Игрок решил переставить верстак: время заказа стоит, купленное
        /// остаётся за игроком и ляжет на новый стол, разметка начинается заново.
        /// </summary>
        private void HandleRemark()
        {
            if (_stage != Stage.Ready)
            {
                return;
            }

            // Пока игрок чертит руну, случайное касание кнопки не должно сбрасывать стол.
            if (strokeInput != null && strokeInput.IsDrawing)
            {
                return;
            }

            if (session != null)
            {
                session.IsPaused = true;
            }

            CancelInvoke(nameof(HidePrompt));
            CancelInvoke(nameof(EnableRemarkButton));
            SetActive(RemarkTransform(), false);
            area.Clear();
            StartMarking();
        }

        /// <summary>
        /// Размещается на дальнем левом углу рабочей зоны верстака.
        /// Не мешает черчению рун и не задевается рукой при сдаче артефакта в портал слева.
        /// </summary>
        private void PlaceRemarkButton()
        {
            if (remarkButton == null)
            {
                return;
            }

            remarkButton.RequirePinch = true;

            Transform zone = area.transform;
            Vector3 local = new Vector3(-area.Size.x * 0.5f - 0.25f, 0.35f, area.Size.y * 0.5f);
            remarkButton.transform.SetPositionAndRotation(zone.TransformPoint(local), zone.rotation);
        }

        private Transform RemarkTransform()
        {
            return remarkButton != null ? remarkButton.transform : null;
        }

        private void HidePrompt()
        {
            if (prompt != null && _stage == Stage.Ready)
            {
                prompt.gameObject.SetActive(false);
            }
        }

        // ---------- Вспомогательное ----------

        private void EnterStage(Stage stage, string message)
        {
            _stage = stage;
            _stageTime = 0f;

            if (stage != Stage.MarkingSecondCorner)
            {
                HideMarkingBeam();
            }

            if (prompt != null)
            {
                prompt.gameObject.SetActive(true);
                prompt.text = message;
            }

            Debug.Log("Настройка верстака: " + stage, this);
        }

        private void UpdateMarkingBeam()
        {
            if (markingBeam == null || _stage != Stage.MarkingSecondCorner || hands == null)
            {
                return;
            }

            Vector3 tip;
            if (!hands.TryGetPinch(out tip))
            {
                var tips = hands.IndexTips;
                if (tips.Count == 0 || tips[0] == null)
                {
                    HideMarkingBeam();
                    return;
                }

                tip = tips[0].position;
            }

            markingBeam.enabled = true;
            markingBeam.positionCount = 2;
            markingBeam.SetPosition(0, _firstCorner + Vector3.up * 0.006f);
            markingBeam.SetPosition(1, new Vector3(tip.x, _firstCorner.y + 0.006f, tip.z));
        }

        private void HideMarkingBeam()
        {
            if (markingBeam != null)
            {
                markingBeam.positionCount = 0;
                markingBeam.enabled = false;
            }
        }

        private void ResetHold()
        {
            _pinchHeld = 0f;
            SetActive(holdIndicator, false);
        }

        private void ShowHoldProgress(Vector3 tip, float progress)
        {
            if (holdIndicator == null)
            {
                return;
            }

            holdIndicator.gameObject.SetActive(true);
            holdIndicator.position = tip;
            holdIndicator.localScale = Vector3.one * Mathf.Lerp(0.005f, 0.025f, Mathf.Clamp01(progress));
        }

        private void ShowButtons(bool visible)
        {
            SetActive(acceptTableButton != null ? acceptTableButton.transform : null, visible);
            SetActive(markManuallyButton != null ? markManuallyButton.transform : null, visible);
        }

        private static void PlaceMarker(Transform marker, Vector3 position)
        {
            if (marker == null)
            {
                return;
            }

            marker.position = position;
            marker.gameObject.SetActive(true);
        }

        private static void SetActive(Transform target, bool active)
        {
            if (target != null)
            {
                target.gameObject.SetActive(active);
            }
        }

        private Vector3 HeadPosition()
        {
            return head != null ? head.position : Vector3.zero;
        }

        /// <summary>
        /// Подсказка плавно держится перед глазами чуть ниже линии взгляда:
        /// её видно, но она не закрывает стол.
        /// </summary>
        private void FollowHead()
        {
            if (prompt == null || head == null || !prompt.gameObject.activeSelf)
            {
                return;
            }

            Vector3 forward = Vector3.ProjectOnPlane(head.forward, Vector3.up);
            if (forward.sqrMagnitude < 0.0001f)
            {
                return;
            }

            Vector3 target = head.position + forward.normalized * promptDistance + Vector3.down * promptBelowEyes;
            Transform text = prompt.transform;

            // В первый кадр подсказка сразу встаёт перед глазами, а не
            // выплывает из начала координат через всю комнату.
            if (!_promptPlaced)
            {
                text.position = target;
                _promptPlaced = true;
                Debug.LogFormat(this, "Подсказка: голова {0}, взгляд {1}, текст {2}",
                    head.position.ToString("F2"), forward.normalized.ToString("F2"), target.ToString("F2"));
            }
            else
            {
                text.position = Vector3.Lerp(text.position, target, 1f - Mathf.Exp(-promptFollowSpeed * Time.deltaTime));
            }

            text.rotation = Quaternion.LookRotation(text.position - head.position, Vector3.up);
        }
    }
}
