using System.Collections.Generic;
using RuneWorkbench.Core.Data;
using TMPro;
using UnityEngine;

namespace RuneWorkbench.MR
{
    /// <summary>
    /// Физический материализованный артефакт, рождённый в результате крафта на верстаке.
    ///
    /// Поддерживает естественный захват щипком и кулаком (с гистерезисом), точный бросок
    /// по кольцевому буферу скорости руки, мягкое магнитное доведение к порталу сдачи,
    /// отскок от плоскости стола и автовозврат над верстак при промахе (никогда не зависает под потолком).
    /// </summary>
    [DefaultExecutionOrder(-10)]
    [RequireComponent(typeof(Rigidbody))]
    public sealed class CraftedArtifact : MonoBehaviour
    {
        public static readonly List<CraftedArtifact> ActiveArtifacts = new List<CraftedArtifact>();

        private const int VelocityBufferSize = 8;
        private static Material _sharedLabelBgMaterial;
        private static Camera _cachedCamera;

        [Tooltip("Радиус сферы захвата, метры")]
        [SerializeField] private float grabRadius = 0.115f;

        [Tooltip("Высота подписи над артефактом, метры")]
        [SerializeField] private float labelHeight = 0.125f;

        public RecipeData Recipe { get; private set; }
        public bool IsBeingDelivered { get; set; }

        private MrGameBridge _bridge;
        private HandTips _hands;
        private TableStrokeInput _strokeInput;
        private WorkbenchAudio _audio;
        private WorkbenchArea _area;
        private DeliveryPortal _portal;
        private Rigidbody _body;
        private Transform _visualRoot;
        private Transform _labelTransform;

        private bool _isGrabbed;
        private bool _grabRightHand;
        private Vector3 _grabPosOffset;
        private Quaternion _grabRotOffset = Quaternion.identity;

        // Кольцевой буфер позиций руки (~90 мс) для чистого и отзывчивого броска без лага
        private readonly Vector3[] _posSamples = new Vector3[VelocityBufferSize];
        private readonly float[] _timeSamples = new float[VelocityBufferSize];
        private int _sampleHead;
        private int _sampleCount;

        private bool _isThrown;
        private Vector3 _throwVelocity;
        private Vector3 _throwSpinAxis = Vector3.up;
        private float _throwSpinSpeed;
        private float _throwElapsed;
        private int _bounceCount;

        private bool _isRecalling;
        private Vector3 _recallStartPos;
        private float _recallElapsed;

        private Vector3 _homePos;
        private Vector3 _hoverAnchorPos;
        private float _spawnTime;

        public void Initialize(RecipeData recipe, MrGameBridge bridge, Material textMaterial, Material artifactMaterial = null)
        {
            Recipe = recipe;
            _bridge = bridge;
            _spawnTime = Time.time;
            _homePos = transform.position;
            _hoverAnchorPos = transform.position;

            _hands = FindAnyObjectByType<HandTips>();
            _strokeInput = FindAnyObjectByType<TableStrokeInput>();
            _audio = FindAnyObjectByType<WorkbenchAudio>();
            _area = FindAnyObjectByType<WorkbenchArea>();
            _portal = FindAnyObjectByType<DeliveryPortal>();

            BuildVisual(recipe, artifactMaterial);
            CreateLabel(recipe, textMaterial);
        }

        private void Awake()
        {
            _body = GetComponent<Rigidbody>();
            _body.isKinematic = true;
            _body.useGravity = false;
            _body.interpolation = RigidbodyInterpolation.Interpolate;

            if (GetComponent<Collider>() == null)
            {
                SphereCollider col = gameObject.AddComponent<SphereCollider>();
                col.radius = grabRadius;
            }
        }

        private void OnEnable()
        {
            if (!ActiveArtifacts.Contains(this))
            {
                ActiveArtifacts.Add(this);
            }
        }

        private void OnDisable()
        {
            ActiveArtifacts.Remove(this);
            if (_isGrabbed && _bridge != null)
            {
                _isGrabbed = false;
                _bridge.SetGrabActive(false);
            }
        }

        private void Update()
        {
            if (IsBeingDelivered)
            {
                return;
            }

            UpdateBillboardLabel();
            UpdateHandGrab();

            if (_isGrabbed)
            {
                return;
            }

            if (_isRecalling)
            {
                UpdateRecall();
                return;
            }

            if (_isThrown)
            {
                UpdateThrownPhysics();
                return;
            }

            // Мягкое парение и медленное вращение модели на месте.
            if (_visualRoot != null)
            {
                _visualRoot.Rotate(Vector3.up, 36f * Time.deltaTime, Space.World);
            }

            float hoverOffset = Mathf.Sin((Time.time - _spawnTime) * 3f) * 0.014f;
            transform.position = _hoverAnchorPos + Vector3.up * hoverOffset;
        }

        private void UpdateThrownPhysics()
        {
            float dt = Time.deltaTime;
            _throwElapsed += dt;

            // Реалистичная гравитация вместо «воздушного шарика»
            _throwVelocity += Vector3.down * (7.5f * dt);
            transform.position += _throwVelocity * dt;

            if (_visualRoot != null)
            {
                _visualRoot.Rotate(_throwSpinAxis, _throwSpinSpeed * dt, Space.World);
            }

            // Мягкий отскок от плоскости реального стола (если артефакт над верстаком)
            float tableFloorY = _area != null && _area.IsDefined
                ? _area.transform.position.y + 0.085f
                : Mathf.Max(0.60f, _homePos.y - 0.04f);

            if (transform.position.y <= tableFloorY && _throwVelocity.y < 0f)
            {
                bool overTable = _area != null && _area.Contains(new Vector3(transform.position.x, tableFloorY, transform.position.z), out _);
                if (overTable && _bounceCount < 2)
                {
                    Vector3 p = transform.position;
                    p.y = tableFloorY;
                    transform.position = p;
                    _throwVelocity.y = -_throwVelocity.y * 0.38f;
                    _throwVelocity.x *= 0.65f;
                    _throwVelocity.z *= 0.65f;
                    _throwSpinSpeed *= 0.55f;
                    _bounceCount++;
                    _audio?.PlayStrokeSpark(transform.position);

                    if (Mathf.Abs(_throwVelocity.y) < 0.28f && _throwVelocity.sqrMagnitude < 0.16f)
                    {
                        SettleAt(transform.position);
                        return;
                    }
                }
            }

            // Если артефакт улетел далеко от верстака, упал ниже стола или промахнулся мимо портала —
            // плавно возвращаем его над верстак, чтобы никогда не застревал под потолком!
            float distFromHome = (transform.position - _homePos).magnitude;
            if (distFromHome > 1.35f || transform.position.y < tableFloorY - 0.28f || _throwElapsed >= 1.55f)
            {
                StartRecall();
            }
        }

        private void StartRecall()
        {
            _isThrown = false;
            _isRecalling = true;
            _recallStartPos = transform.position;
            _recallElapsed = 0f;
            _audio?.PlayPurchase(_homePos);
        }

        private void UpdateRecall()
        {
            _recallElapsed += Time.deltaTime;
            float t = Mathf.Clamp01(_recallElapsed / 0.35f);
            float ease = t * t * (3f - 2f * t);

            // Лёгкая дуга возврата к верстаку
            Vector3 pos = Vector3.Lerp(_recallStartPos, _homePos, ease);
            pos.y += Mathf.Sin(ease * Mathf.PI) * 0.10f;
            transform.position = pos;

            if (_visualRoot != null)
            {
                _visualRoot.localScale = Vector3.Lerp(_visualRoot.localScale, Vector3.one, 12f * Time.deltaTime);
                _visualRoot.Rotate(Vector3.up, 260f * Time.deltaTime, Space.World);
            }

            if (t >= 1f)
            {
                _isRecalling = false;
                SettleAt(_homePos);
            }
        }

        private void SettleAt(Vector3 pos)
        {
            _isThrown = false;
            _isRecalling = false;
            _hoverAnchorPos = pos;
            transform.position = pos;
            _spawnTime = Time.time;
        }

        private void UpdateBillboardLabel()
        {
            if (_labelTransform == null)
            {
                return;
            }

            if (_cachedCamera == null)
            {
                _cachedCamera = Camera.main;
                if (_cachedCamera == null)
                {
                    return;
                }
            }

            Vector3 dir = _labelTransform.position - _cachedCamera.transform.position;
            if (dir.sqrMagnitude > 0.0001f)
            {
                _labelTransform.rotation = Quaternion.LookRotation(dir);
            }
        }

        private void UpdateHandGrab()
        {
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
                    float follow = 1f - Mathf.Exp(-30f * dt);

                    transform.position = Vector3.Lerp(transform.position, targetPos, follow);
                    if (_visualRoot != null)
                    {
                        _visualRoot.rotation = Quaternion.Slerp(_visualRoot.rotation, targetRot, follow);
                        _visualRoot.localScale = Vector3.Lerp(_visualRoot.localScale, Vector3.one * 1.07f, 14f * dt);
                    }

                    RecordVelocitySample(targetPos, Time.time);
                }
                else
                {
                    ReleaseFromHand();
                }

                return;
            }

            // Hover-подсветка масштабом при приближении ладони/пальца
            if (_visualRoot != null && !_isThrown && !_isRecalling)
            {
                bool near = (_bridge == null || !_bridge.IsGrabActive) && _hands.IsAnyHandNear(transform.position, grabRadius * 1.45f);
                Vector3 targetScale = near ? Vector3.one * 1.14f : Vector3.one;
                _visualRoot.localScale = Vector3.Lerp(_visualRoot.localScale, targetScale, 14f * Time.deltaTime);
            }

            if (_bridge != null && _bridge.IsGrabActive)
            {
                return;
            }

            if (_strokeInput != null && _strokeInput.IsDrawing)
            {
                return;
            }

            float radiusSqr = grabRadius * grabRadius;
            if (TryStartHandGrab(true, radiusSqr))
            {
                return;
            }

            TryStartHandGrab(false, radiusSqr);
        }

        private bool TryStartHandGrab(bool rightHand, float radiusSqr)
        {
            if (!_hands.TryGetHandGrab(rightHand, out Vector3 grabPos, out Quaternion handRot, isHolding: false))
            {
                return false;
            }

            if ((grabPos - transform.position).sqrMagnitude > radiusSqr)
            {
                return false;
            }

            _isGrabbed = true;
            _isThrown = false;
            _isRecalling = false;
            _grabRightHand = rightHand;
            _grabPosOffset = Quaternion.Inverse(handRot) * (transform.position - grabPos);
            _grabPosOffset = Vector3.ClampMagnitude(_grabPosOffset, 0.055f);
            _grabRotOffset = Quaternion.Inverse(handRot) * (_visualRoot != null ? _visualRoot.rotation : transform.rotation);

            _sampleHead = 0;
            _sampleCount = 0;
            RecordVelocitySample(transform.position, Time.time);

            _bridge?.SetGrabActive(true);
            _audio?.PlayPurchase(transform.position);
            return true;
        }

        private void ReleaseFromHand()
        {
            _isGrabbed = false;
            _bridge?.SetGrabActive(false);

            Vector3 releaseVel = ComputeReleaseVelocity();
            float speed = releaseVel.magnitude;

            if (speed > 0.30f)
            {
                _isThrown = true;
                _throwElapsed = 0f;
                _bounceCount = 0;
                _throwVelocity = ApplyPortalAimAssist(Vector3.ClampMagnitude(releaseVel * 1.15f, 4.2f));
                _throwSpinAxis = Vector3.Cross(Vector3.up, _throwVelocity);
                if (_throwSpinAxis.sqrMagnitude < 0.001f)
                {
                    _throwSpinAxis = Vector3.up;
                }
                else
                {
                    _throwSpinAxis.Normalize();
                }
                _throwSpinSpeed = Mathf.Clamp(speed * 180f, 120f, 420f);
            }
            else
            {
                // Аккуратно отпущен без броска: если над столом — мягко парит здесь, иначе возвращается на верстак
                float tableY = _area != null && _area.IsDefined ? _area.transform.position.y : _homePos.y - 0.1f;
                bool reasonable = (transform.position - _homePos).magnitude <= 0.85f && transform.position.y >= tableY;
                if (reasonable)
                {
                    SettleAt(transform.position);
                }
                else
                {
                    StartRecall();
                }
            }
        }

        /// <summary>
        /// Магнитная доводка броска к порталу сдачи: если игрок бросил артефакт примерно в сторону портала
        /// (в пределах конуса 34°), траектория мягко подстраивается баллистической дугой прямо в центр вихря.
        /// </summary>
        private Vector3 ApplyPortalAimAssist(Vector3 velocity)
        {
            if (_portal == null || !_portal.isActiveAndEnabled)
            {
                return velocity;
            }

            Vector3 portalCenter = _portal.transform.position + Vector3.up * 0.19f;
            Vector3 toPortal = portalCenter - transform.position;
            float dist = toPortal.magnitude;
            float maxDist = _portal.HasMagneticBoost ? 2.40f : 1.85f;
            float maxCone = _portal.HasMagneticBoost ? 46f : 34f;
            if (dist < 0.15f || dist > maxDist)
            {
                return velocity;
            }

            Vector3 horizVel = new Vector3(velocity.x, 0f, velocity.z);
            Vector3 horizToPortal = new Vector3(toPortal.x, 0f, toPortal.z);
            if (horizVel.sqrMagnitude < 0.05f || horizToPortal.sqrMagnitude < 0.02f)
            {
                return velocity;
            }

            float angle = Vector3.Angle(horizVel, horizToPortal);
            if (angle > maxCone)
            {
                return velocity;
            }

            // Рассчитываем точную баллистическую скорость до центра портала за flightTime
            float flightTime = Mathf.Clamp(dist / Mathf.Max(1.4f, velocity.magnitude), 0.18f, 0.55f);
            Vector3 idealVel = toPortal / flightTime - Vector3.down * (0.5f * 7.5f * flightTime);
            float assist = Mathf.Lerp(_portal.HasMagneticBoost ? 0.92f : 0.85f, 0.35f, angle / maxCone);
            return Vector3.Lerp(velocity, idealVel, assist);
        }

        private void RecordVelocitySample(Vector3 pos, float time)
        {
            _posSamples[_sampleHead] = pos;
            _timeSamples[_sampleHead] = time;
            _sampleHead = (_sampleHead + 1) % VelocityBufferSize;
            if (_sampleCount < VelocityBufferSize)
            {
                _sampleCount++;
            }
        }

        private Vector3 ComputeReleaseVelocity()
        {
            if (_sampleCount < 2)
            {
                return Vector3.zero;
            }

            int newestIdx = (_sampleHead - 1 + VelocityBufferSize) % VelocityBufferSize;
            int oldestIdx = (_sampleHead - _sampleCount + VelocityBufferSize) % VelocityBufferSize;

            float dt = _timeSamples[newestIdx] - _timeSamples[oldestIdx];
            if (dt < 0.008f)
            {
                return Vector3.zero;
            }

            return (_posSamples[newestIdx] - _posSamples[oldestIdx]) / dt;
        }

        private void BuildVisual(RecipeData recipe, Material artifactMaterial)
        {
            GameObject visualHolder = new GameObject("VisualRoot");
            visualHolder.transform.SetParent(transform, false);
            _visualRoot = visualHolder.transform;

            if (recipe != null && recipe.resultPrefab != null)
            {
                GameObject visual = Instantiate(recipe.resultPrefab, _visualRoot, false);
                visual.name = "ArtifactVisual";

                Collider[] childColliders = visual.GetComponentsInChildren<Collider>(true);
                for (int i = 0; i < childColliders.Length; i++)
                {
                    Destroy(childColliders[i]);
                }

                FitVisualToSize(visual.transform, 0.165f);
                return;
            }

            GameObject core = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            core.name = "CoreVisual";
            core.transform.SetParent(_visualRoot, false);
            core.transform.localScale = new Vector3(0.08f, 0.055f, 0.08f);

            Collider col = core.GetComponent<Collider>();
            if (col != null)
            {
                Destroy(col);
            }

            Renderer rend = core.GetComponent<Renderer>();
            if (rend != null)
            {
                rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                rend.receiveShadows = false;
                if (artifactMaterial != null)
                {
                    rend.sharedMaterial = artifactMaterial;
                }
            }
        }

        private void CreateLabel(RecipeData recipe, Material textMaterial)
        {
            GameObject labelObj = new GameObject("Label");
            labelObj.transform.SetParent(transform, false);
            labelObj.transform.localPosition = Vector3.up * labelHeight;
            _labelTransform = labelObj.transform;

            GameObject plate = GameObject.CreatePrimitive(PrimitiveType.Quad);
            plate.name = "LabelBg";
            plate.transform.SetParent(labelObj.transform, false);
            plate.transform.localPosition = new Vector3(0f, 0f, 0.004f);
            plate.transform.localScale = new Vector3(0.24f, 0.036f, 1f);
            Destroy(plate.GetComponent<Collider>());

            Renderer plateRend = plate.GetComponent<Renderer>();
            if (plateRend != null)
            {
                plateRend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                plateRend.receiveShadows = false;
                if (_sharedLabelBgMaterial == null)
                {
                    Shader unlit = Shader.Find("Universal Render Pipeline/Unlit");
                    if (unlit != null)
                    {
                        _sharedLabelBgMaterial = new Material(unlit);
                        _sharedLabelBgMaterial.color = new Color(0.11f, 0.07f, 0.04f, 1f);
                    }
                }
                if (_sharedLabelBgMaterial != null)
                {
                    plateRend.sharedMaterial = _sharedLabelBgMaterial;
                }
            }

            TextMeshPro tmp = labelObj.AddComponent<TextMeshPro>();
            if (textMaterial != null)
            {
                tmp.fontSharedMaterial = textMaterial;
            }

            tmp.rectTransform.sizeDelta = new Vector2(0.25f, 0.04f);
            tmp.fontSize = 0.155f;
            tmp.color = new Color(1f, 0.90f, 0.52f);
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.text = recipe != null ? recipe.displayName : "Артефакт";
        }

        private static void FitVisualToSize(Transform visual, float targetSize)
        {
            Transform root = visual.parent;
            visual.localPosition = Vector3.zero;
            visual.localRotation = Quaternion.identity;

            MeshFilter[] filters = visual.GetComponentsInChildren<MeshFilter>(true);
            Bounds bounds = new Bounds();
            bool hasBounds = false;

            for (int i = 0; i < filters.Length; i++)
            {
                Mesh mesh = filters[i].sharedMesh;
                if (mesh == null)
                {
                    continue;
                }

                Matrix4x4 toRoot = root.worldToLocalMatrix * filters[i].transform.localToWorldMatrix;
                Vector3 min = mesh.bounds.min;
                Vector3 max = mesh.bounds.max;

                for (int corner = 0; corner < 8; corner++)
                {
                    Vector3 local = new Vector3(
                        (corner & 1) == 0 ? min.x : max.x,
                        (corner & 2) == 0 ? min.y : max.y,
                        (corner & 4) == 0 ? min.z : max.z);
                    Vector3 point = toRoot.MultiplyPoint3x4(local);

                    if (hasBounds)
                    {
                        bounds.Encapsulate(point);
                    }
                    else
                    {
                        bounds = new Bounds(point, Vector3.zero);
                        hasBounds = true;
                    }
                }
            }

            float largest = Mathf.Max(bounds.size.x, Mathf.Max(bounds.size.y, bounds.size.z));
            if (!hasBounds || largest <= Mathf.Epsilon)
            {
                return;
            }

            float scale = targetSize / largest;
            visual.localScale *= scale;
            visual.localPosition = -bounds.center * scale;
        }
    }
}
