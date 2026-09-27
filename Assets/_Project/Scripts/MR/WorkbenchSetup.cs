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
    /// Только когда зона готова, стартует сессия и появляются ингредиенты.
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
        [SerializeField] private IngredientSpawner spawner;
        [SerializeField] private GameSession session;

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

        [Header("Ожидание комнаты")]
        [Tooltip("Сколько ждать стол от MRUK, прежде чем перейти к ручной разметке, секунды. " +
                 "Через Link комната может не прийти вовсе")]
        [SerializeField] private float roomWaitTime = 4f;

        [Header("Разметка")]
        [Tooltip("Сколько держать щипок, чтобы угол отметился, секунды. " +
                 "Отсекает мгновенные ложные щипки трекинга")]
        [SerializeField] private float pinchHoldTime = 0.3f;

        [SerializeField] private float minEdgeLength = 0.25f;
        [SerializeField] private float maxEdgeLength = 3f;

        [Tooltip("Углы на разной высоте — значит, один из них не на столе")]
        [SerializeField] private float maxHeightDifference = 0.06f;

        [Tooltip("Глубина зоны от ближнего края, метры")]
        [SerializeField] private float areaDepth = 0.4f;

        [Tooltip("Кончик пальца чуть выше столешницы: кость — в подушечке, а не на коже")]
        [SerializeField] private float fingertipThickness = 0.005f;

        [Header("Размещение подсказки")]
        [SerializeField] private float promptDistance = 1f;
        [SerializeField] private float promptBelowEyes = 0.15f;
        [SerializeField] private float promptFollowSpeed = 3f;

        private Stage _stage;
        private float _stageTime;

        private Vector3 _pinchStart;
        private float _pinchHeld;
        private bool _awaitingRelease;
        private Vector3 _firstCorner;
        private bool _promptPlaced;
        private bool _sessionStarted;

        private void OnEnable()
        {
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

        private void Start()
        {
            SetActive(firstCornerMarker, false);
            SetActive(secondCornerMarker, false);
            SetActive(holdIndicator, false);
            SetActive(RemarkTransform(), false);
            ShowButtons(false);
            EnterStage(Stage.WaitingForRoom, "Ищем стол…");
        }

        private void Update()
        {
            _stageTime += Time.deltaTime;

            switch (_stage)
            {
                case Stage.WaitingForRoom:
                    UpdateWaitingForRoom();
                    break;
                case Stage.MarkingFirstCorner:
                case Stage.MarkingSecondCorner:
                    UpdateMarking();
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
            SetActive(firstCornerMarker, false);
            SetActive(secondCornerMarker, false);
            ResetHold();
            EnterStage(Stage.MarkingFirstCorner,
                "Сделайте щипок на левом ближнем углу стола");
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

            // Угол — там, где щипок начался: пока его держат, рука
            // может немного уехать.
            if (_pinchHeld == 0f)
            {
                _pinchStart = tip;
            }

            _pinchHeld += Time.deltaTime;
            ShowHoldProgress(_pinchStart, _pinchHeld / pinchHoldTime);

            if (_pinchHeld >= pinchHoldTime)
            {
                Vector3 corner = _pinchStart;
                ResetHold();
                _awaitingRelease = true;
                HandleCornerMarked(corner);
            }
        }

        private void HandleCornerMarked(Vector3 corner)
        {
            if (_stage == Stage.MarkingFirstCorner)
            {
                _firstCorner = corner;
                PlaceMarker(firstCornerMarker, corner);
                EnterStage(Stage.MarkingSecondCorner,
                    "Теперь щипок на правом ближнем углу");
                return;
            }

            string problem = ValidateEdge(_firstCorner, corner);
            if (problem != null)
            {
                SetActive(secondCornerMarker, false);
                EnterStage(Stage.MarkingSecondCorner, problem + "\nСделайте щипок на правом ближнем углу ещё раз");
                return;
            }

            PlaceMarker(secondCornerMarker, corner);
            DefineAreaFromEdge(_firstCorner, corner);
            Finish();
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
        /// Зона ложится от ближнего края вглубь стола. Какой угол игрок
        /// коснулся первым, неважно: «вглубь» — это направление от него.
        /// </summary>
        private void DefineAreaFromEdge(Vector3 first, Vector3 second)
        {
            Vector3 edge = second - first;
            edge.y = 0f;

            Vector3 middle = (first + second) * 0.5f;
            middle.y -= fingertipThickness;

            Vector3 depthAxis = Vector3.Cross(edge.normalized, Vector3.up);
            Vector3 toTable = middle - HeadPosition();
            if (Vector3.Dot(depthAxis, toTable) < 0f)
            {
                depthAxis = -depthAxis;
            }

            Vector3 center = middle + depthAxis * (areaDepth * 0.5f);
            Pose pose = new Pose(center, Quaternion.LookRotation(depthAxis, Vector3.up));
            area.Define(pose, new Vector2(edge.magnitude, areaDepth));
        }

        // ---------- Завершение ----------

        private void Finish()
        {
            ShowButtons(false);
            SetActive(holdIndicator, false);
            SetActive(firstCornerMarker, false);
            SetActive(secondCornerMarker, false);
            EnterStage(Stage.Ready, "Верстак готов!");

            // Подсказка ещё пару секунд висит, потом исчезает.
            Invoke(nameof(HidePrompt), 2f);

            if (spawner != null)
            {
                spawner.Refill();
            }

            PlaceRemarkButton();
            SetActive(RemarkTransform(), true);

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

        /// <summary>
        /// Игрок решил переставить верстак: время заказа стоит, предметы
        /// убираются вместе с зоной, и выбор стола начинается заново.
        /// </summary>
        private void HandleRemark()
        {
            if (_stage != Stage.Ready)
            {
                return;
            }

            if (session != null)
            {
                session.IsPaused = true;
            }

            CancelInvoke(nameof(HidePrompt));
            SetActive(RemarkTransform(), false);
            area.Clear();
            ChooseTable();
        }

        /// <summary>
        /// Слева от зоны, за её краем: так кнопку не задеть, пока чертишь
        /// руну, но она всегда под рукой.
        /// </summary>
        private void PlaceRemarkButton()
        {
            if (remarkButton == null)
            {
                return;
            }

            Transform zone = area.transform;
            Vector3 local = new Vector3(-area.Size.x * 0.5f - 0.08f, 0.1f, -area.Size.y * 0.5f);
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

            if (prompt != null)
            {
                prompt.gameObject.SetActive(true);
                prompt.text = message;
            }

            Debug.Log("Настройка верстака: " + stage, this);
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
