using RuneWorkbench.Core.Data;
using UnityEngine;

namespace RuneWorkbench.MR
{
    /// <summary>
    /// Естественный захват ингредиента на верстаке (щипок или кулак с гистерезисом).
    /// Пока предмет в руке, черчение рун приостановлено.
    /// Отпущенный или брошенный мимо рабочей зоны ингредиент красиво улетает и возвращает монеты в кошелёк.
    /// </summary>
    [DefaultExecutionOrder(-10)]
    [RequireComponent(typeof(Rigidbody))]
    public sealed class IngredientGrab : MonoBehaviour
    {
        private const int VelocityBufferSize = 6;

        [Tooltip("Радиус зоны захвата вокруг предмета, метры")]
        [SerializeField] private float grabRadius = 0.085f;

        private MrGameBridge _bridge;
        private WorkbenchArea _area;
        private IngredientData _ingredient;
        private HandTips _hands;
        private TableStrokeInput _strokeInput;
        private WorkbenchAudio _audio;

        private bool _isGrabbed;
        private bool _grabRightHand;
        private Vector3 _grabPosOffset;
        private Quaternion _grabRotOffset = Quaternion.identity;
        private Vector3 _baseScale = Vector3.one;

        private readonly Vector3[] _posSamples = new Vector3[VelocityBufferSize];
        private readonly float[] _timeSamples = new float[VelocityBufferSize];
        private int _sampleHead;
        private int _sampleCount;

        private bool _isTossingOut;
        private Vector3 _tossVelocity;
        private float _tossElapsed;

        public void Initialize(IngredientData ingredient, MrGameBridge bridge, WorkbenchArea area)
        {
            _ingredient = ingredient;
            _bridge = bridge;
            _area = area;
            _hands = FindAnyObjectByType<HandTips>();
            _strokeInput = FindAnyObjectByType<TableStrokeInput>();
            _audio = FindAnyObjectByType<WorkbenchAudio>();
            _baseScale = transform.localScale;
            ResetRuntimeState();

            if (ingredient != null && ingredient.visualScale > 1f)
            {
                SphereCollider col = GetComponent<SphereCollider>();
                if (col != null)
                {
                    col.radius = grabRadius * ingredient.visualScale;
                }
            }
        }

        /// <summary>Быстрый сброс состояния при повторном использовании объекта из пула WorkbenchItems.</summary>
        public void ResetFromPool(IngredientData ingredient, MrGameBridge bridge, WorkbenchArea area)
        {
            _ingredient = ingredient;
            _bridge = bridge;
            _area = area;
            _baseScale = Vector3.one;
            ResetRuntimeState();
        }

        private void ResetRuntimeState()
        {
            if (_isGrabbed)
            {
                _isGrabbed = false;
                _bridge?.SetGrabActive(false);
            }
            _isTossingOut = false;
            _tossElapsed = 0f;
            _sampleHead = 0;
            _sampleCount = 0;
        }

        private void Awake()
        {
            Rigidbody body = GetComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            body.interpolation = RigidbodyInterpolation.Interpolate;

            if (GetComponent<Collider>() == null)
            {
                SphereCollider col = gameObject.AddComponent<SphereCollider>();
                col.radius = grabRadius;
            }
        }

        private void OnDisable()
        {
            if (_isGrabbed)
            {
                _isGrabbed = false;
                _bridge?.SetGrabActive(false);
            }
        }

        private void Update()
        {
            if (_isTossingOut)
            {
                float dt = Time.deltaTime;
                _tossElapsed += dt;
                _tossVelocity += Vector3.down * (6.5f * dt);
                transform.position += _tossVelocity * dt;
                transform.Rotate(Vector3.one, 320f * dt, Space.World);
                transform.localScale = Vector3.Lerp(_baseScale, Vector3.zero, Mathf.Clamp01(_tossElapsed / 0.24f));

                if (_tossElapsed >= 0.24f)
                {
                    _isTossingOut = false;
                    _bridge?.RemoveFromWorkbench(_ingredient);
                }

                return;
            }

            if (_hands == null)
            {
                return;
            }

            if (_isGrabbed)
            {
                if (_hands.TryGetHandGrab(_grabRightHand, out Vector3 handPos, out Quaternion handRot, isHolding: true))
                {
                    float dt = Mathf.Max(Time.deltaTime, 0.001f);
                    Vector3 targetPos = handPos + handRot * _grabPosOffset;
                    Quaternion targetRot = handRot * _grabRotOffset;
                    float follow = 1f - Mathf.Exp(-28f * dt);
                    transform.position = Vector3.Lerp(transform.position, targetPos, follow);
                    transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, follow);
                    transform.localScale = Vector3.Lerp(transform.localScale, _baseScale * 1.07f, 14f * dt);
                    RecordSample(targetPos, Time.time);
                }
                else
                {
                    ReleaseIngredient();
                }

                return;
            }

            float radius = grabRadius * Mathf.Max(1f, _ingredient != null ? _ingredient.visualScale : 1f);
            float radiusSqr = radius * radius;
            Vector3 center = transform.position + Vector3.up * 0.045f;

            bool isHovering = (_bridge == null || !_bridge.IsGrabActive) && _hands.IsAnyHandNear(center, radius * 1.35f);
            Vector3 desiredScale = isHovering ? _baseScale * 1.12f : _baseScale;
            transform.localScale = Vector3.Lerp(transform.localScale, desiredScale, 14f * Time.deltaTime);

            if (_bridge != null && _bridge.IsGrabActive)
            {
                return;
            }

            if (_strokeInput != null && _strokeInput.IsDrawing)
            {
                return;
            }

            if (TryStartGrab(true, center, radiusSqr))
            {
                return;
            }

            TryStartGrab(false, center, radiusSqr);
        }

        private bool TryStartGrab(bool rightHand, Vector3 center, float radiusSqr)
        {
            if (!_hands.TryGetHandGrab(rightHand, out Vector3 grabPos, out Quaternion handRot, isHolding: false))
            {
                return false;
            }

            if ((grabPos - center).sqrMagnitude > radiusSqr)
            {
                return false;
            }

            _isGrabbed = true;
            _grabRightHand = rightHand;
            _grabPosOffset = Quaternion.Inverse(handRot) * (transform.position - grabPos);
            _grabPosOffset = Vector3.ClampMagnitude(_grabPosOffset, 0.055f);
            _grabRotOffset = Quaternion.Inverse(handRot) * transform.rotation;

            _sampleHead = 0;
            _sampleCount = 0;
            RecordSample(transform.position, Time.time);

            _bridge?.SetGrabActive(true);
            _audio?.PlayPurchase(transform.position);
            return true;
        }

        private void ReleaseIngredient()
        {
            _isGrabbed = false;
            _bridge?.SetGrabActive(false);

            Vector3 vel = ComputeVelocity();
            bool outside = _area == null || !_area.Contains(transform.position, out _);

            if (outside || vel.magnitude > 0.75f)
            {
                // Короткая красивая дуга выброса перед возвратом монет в лавку
                _isTossingOut = true;
                _tossElapsed = 0f;
                _tossVelocity = vel.magnitude > 0.25f
                    ? Vector3.ClampMagnitude(vel, 3.0f)
                    : Vector3.up * 0.45f;
            }
        }

        private void RecordSample(Vector3 pos, float time)
        {
            _posSamples[_sampleHead] = pos;
            _timeSamples[_sampleHead] = time;
            _sampleHead = (_sampleHead + 1) % VelocityBufferSize;
            if (_sampleCount < VelocityBufferSize)
            {
                _sampleCount++;
            }
        }

        private Vector3 ComputeVelocity()
        {
            if (_sampleCount < 2)
            {
                return Vector3.zero;
            }

            int newest = (_sampleHead - 1 + VelocityBufferSize) % VelocityBufferSize;
            int oldest = (_sampleHead - _sampleCount + VelocityBufferSize) % VelocityBufferSize;
            float dt = _timeSamples[newest] - _timeSamples[oldest];
            if (dt < 0.008f)
            {
                return Vector3.zero;
            }

            return (_posSamples[newest] - _posSamples[oldest]) / dt;
        }
    }
}
