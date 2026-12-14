using UnityEngine;

namespace RuneWorkbench.MR
{
    /// <summary>
    /// Деревянная боковая ручка для свободного перетаскивания MR-окон (лавочки, доски заказов).
    /// Учитывает все нюансы MR:
    /// - Блокирует черчение рун и захват предметов на время перетаскивания (bridge.SetGrabActive);
    /// - Всегда держит окно строго по горизонту (без завала/переворота) и мягко поворачивает лицом к игроку;
    /// - Не даёт утопить окно под столешницу или унести вне зоны досягаемости;
    /// - Синхронно переносит привязанный компаньон (например, панель управления MrControlPanel над OrderBoard).
    /// </summary>
    [DefaultExecutionOrder(-12)]
    public sealed class WindowDragHandle : MonoBehaviour
    {
        [SerializeField] private Transform targetWindow;
        [Tooltip("Опциональный объект-компаньон, который движется строго вместе с окном (например, MrControlPanel)")]
        [SerializeField] private Transform syncedCompanion;
        [SerializeField] private HandTips hands;
        [SerializeField] private MrGameBridge bridge;
        [SerializeField] private TableStrokeInput strokeInput;
        [SerializeField] private new WorkbenchAudio audio;
        [SerializeField] private WorkbenchArea area;
        [SerializeField] private Transform head;
        [SerializeField] private Transform handleVisual;

        [SerializeField] private float grabRadius = 0.075f;
        [SerializeField] private float pitchDegrees = 0f;

        private bool _isDragging;
        private bool _dragRightHand;
        private Vector3 _windowOffsetFromHand;
        private Vector3 _companionLocalOffset;
        private Quaternion _companionLocalRot = Quaternion.identity;
        private Vector3 _baseHandleScale = Vector3.one;
        private Quaternion _grabStartHandRot = Quaternion.identity;
        private Quaternion _grabStartBaseRot = Quaternion.identity;
        private float _userPitchOffset;
        private float _userYawOffset;
        private float _grabStartPitchOffset;
        private float _grabStartYawOffset;
        private bool _subscribedArea;

        private void Awake()
        {
            if (handleVisual != null)
            {
                _baseHandleScale = handleVisual.localScale;
            }
        }

        private void Start()
        {
            if (area != null)
            {
                area.Defined += HandleAreaDefined;
                _subscribedArea = true;
            }
        }

        private void OnDestroy()
        {
            if (_subscribedArea && area != null)
            {
                area.Defined -= HandleAreaDefined;
                _subscribedArea = false;
            }
        }

        private void HandleAreaDefined()
        {
            _userPitchOffset = 0f;
            _userYawOffset = 0f;
        }

        private void OnDisable()
        {
            if (_isDragging)
            {
                _isDragging = false;
                bridge?.SetGrabActive(false);
            }
        }

        private void Update()
        {
            if (hands == null || targetWindow == null)
            {
                return;
            }

            if (_isDragging)
            {
                if (hands.TryGetHandGrab(_dragRightHand, out Vector3 handPos, out Quaternion handRot, isHolding: true))
                {
                    UpdateDragTransform(handPos, handRot);
                    if (handleVisual != null)
                    {
                        handleVisual.localScale = Vector3.Lerp(handleVisual.localScale, _baseHandleScale * 1.07f, 14f * Time.deltaTime);
                    }
                }
                else
                {
                    StopDrag();
                }

                return;
            }

            // Мягкая hover-подсветка масштабом, чтобы было понятно, что за ручку можно взяться
            if (handleVisual != null)
            {
                bool near = (bridge == null || !bridge.IsGrabActive) && hands.IsAnyHandNear(transform.position, grabRadius * 1.35f);
                Vector3 desired = near ? _baseHandleScale * 1.13f : _baseHandleScale;
                handleVisual.localScale = Vector3.Lerp(handleVisual.localScale, desired, 14f * Time.deltaTime);
            }

            if (bridge != null && bridge.IsGrabActive)
            {
                return;
            }

            if (strokeInput != null && strokeInput.IsDrawing)
            {
                return;
            }

            float radiusSqr = grabRadius * grabRadius;
            if (TryStartDrag(true, radiusSqr))
            {
                return;
            }

            TryStartDrag(false, radiusSqr);
        }

        private bool TryStartDrag(bool rightHand, float radiusSqr)
        {
            if (!hands.TryGetHandGrab(rightHand, out Vector3 grabPos, out Quaternion grabRot, isHolding: false))
            {
                return false;
            }

            if ((grabPos - transform.position).sqrMagnitude > radiusSqr)
            {
                return false;
            }

            _isDragging = true;
            _dragRightHand = rightHand;
            _windowOffsetFromHand = targetWindow.position - grabPos;
            _grabStartHandRot = grabRot;

            Vector3 horizLook = head != null ? targetWindow.position - head.position : targetWindow.forward;
            horizLook.y = 0f;
            _grabStartBaseRot = horizLook.sqrMagnitude > 0.002f
                ? Quaternion.LookRotation(horizLook.normalized, Vector3.up)
                : targetWindow.rotation;
            _grabStartPitchOffset = _userPitchOffset;
            _grabStartYawOffset = _userYawOffset;

            if (syncedCompanion != null)
            {
                _companionLocalOffset = targetWindow.InverseTransformPoint(syncedCompanion.position);
                _companionLocalRot = Quaternion.Inverse(targetWindow.rotation) * syncedCompanion.rotation;
            }

            bridge?.SetGrabActive(true);
            audio?.PlayPurchase(transform.position);
            return true;
        }

        private void StopDrag()
        {
            _isDragging = false;
            bridge?.SetGrabActive(false);
            audio?.PlayStrokeSpark(transform.position);
        }

        private void UpdateDragTransform(Vector3 handPos, Quaternion handRot)
        {
            float dt = Mathf.Max(Time.deltaTime, 0.001f);
            Vector3 desiredPos = handPos + _windowOffsetFromHand;

            // Ограничение по высоте (не утопить под реальный стол и не унести под потолок)
            float minY = area != null && area.IsDefined ? area.transform.position.y + 0.015f : 0.50f;
            float maxY = head != null ? head.position.y + 0.35f : 1.75f;
            desiredPos.y = Mathf.Clamp(desiredPos.y, minY, maxY);

            // Ограничение дистанции от игрока (0.28..1.65м), чтобы окно не потерялось в стене
            if (head != null)
            {
                Vector3 fromHead = desiredPos - head.position;
                float dist = fromHead.magnitude;
                if (dist > 0.001f)
                {
                    float clampedDist = Mathf.Clamp(dist, 0.28f, 1.65f);
                    desiredPos = head.position + fromHead * (clampedDist / dist);
                }
            }

            float follow = 1f - Mathf.Exp(-20f * dt);
            targetWindow.position = Vector3.Lerp(targetWindow.position, desiredPos, follow);

            // Мягко разворачиваем окно лицом к игроку + позволяем чуть наклонять панель поворотом кисти (zero roll)
            Quaternion worldDelta = handRot * Quaternion.Inverse(_grabStartHandRot);
            Quaternion localDelta = Quaternion.Inverse(_grabStartBaseRot) * worldDelta * _grabStartBaseRot;
            float deltaPitch = Mathf.DeltaAngle(0f, localDelta.eulerAngles.x);
            float deltaYaw = Mathf.DeltaAngle(0f, localDelta.eulerAngles.y);
            _userPitchOffset = Mathf.Clamp(_grabStartPitchOffset + deltaPitch * 0.75f, -30f, 30f);
            _userYawOffset = Mathf.Clamp(_grabStartYawOffset + deltaYaw * 0.75f, -35f, 35f);

            if (head != null)
            {
                Vector3 horizLook = targetWindow.position - head.position;
                horizLook.y = 0f;
                if (horizLook.sqrMagnitude > 0.002f)
                {
                    Quaternion desiredRot = Quaternion.LookRotation(horizLook.normalized, Vector3.up)
                                            * Quaternion.Euler(pitchDegrees + _userPitchOffset, _userYawOffset, 0f);
                    targetWindow.rotation = Quaternion.Slerp(targetWindow.rotation, desiredRot, follow);
                }
            }

            // Синхронно переносим компаньон (например, MrControlPanel над OrderBoard)
            if (syncedCompanion != null)
            {
                syncedCompanion.SetPositionAndRotation(
                    targetWindow.TransformPoint(_companionLocalOffset),
                    targetWindow.rotation * _companionLocalRot);
            }
        }
    }
}
