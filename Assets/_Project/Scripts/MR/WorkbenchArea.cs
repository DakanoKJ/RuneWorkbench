using System;
using RuneWorkbench.Core.Common;
using UnityEngine;

namespace RuneWorkbench.MR
{
    /// <summary>
    /// Рабочая зона на столе: где игрок чертит руны и где лежат ингредиенты.
    /// Откуда она взялась — разметка рукой или стол из MRUK — остальному
    /// коду неважно: черчение и спавн спрашивают только эту зону.
    ///
    /// Оси зоны: Y — нормаль столешницы, X — вдоль ближнего края вправо от
    /// игрока, Z — вглубь стола от игрока. Центр объекта — центр зоны на
    /// поверхности.
    /// </summary>
    public sealed class WorkbenchArea : MonoBehaviour
    {
        [Tooltip("Контур зоны: без него игрок не видит, где верстак")]
        [SerializeField] private LineRenderer outline;

        [Tooltip("Светящийся алхимический коврик-круг на поверхности верстака")]
        [SerializeField] private Transform runicMat;

        [SerializeField] private Renderer runicMatRenderer;

        private static readonly int AspectId = Shader.PropertyToID("_Aspect");
        private static readonly int GlowColorId = Shader.PropertyToID("_GlowColor");
        private static readonly int AccentColorId = Shader.PropertyToID("_AccentColor");
        private static readonly int SpinSpeedId = Shader.PropertyToID("_SpinSpeed");
        private static readonly int IntensityId = Shader.PropertyToID("_Intensity");

        private static readonly Color DefaultGlow = new Color(1.0f, 0.68f, 0.20f, 1f);
        private static readonly Color DefaultAccent = new Color(1.0f, 0.88f, 0.48f, 1f);
        private static readonly Color ErrorGlow = new Color(1.0f, 0.18f, 0.10f, 1f);
        private static readonly Color ErrorAccent = new Color(1.0f, 0.55f, 0.35f, 1f);

        private MaterialPropertyBlock _matPropBlock;
        private OVRSpatialAnchor _spatialAnchor;

        private Color _targetGlow = DefaultGlow;
        private Color _targetAccent = DefaultAccent;
        private float _targetSpin = 1.0f;
        private Color _currentGlow = DefaultGlow;
        private Color _currentAccent = DefaultAccent;
        private float _currentSpin = 1.0f;
        private float _errorFlashUntil;

        /// <summary>Ширина (X) и глубина (Z) зоны, метры.</summary>
        public Vector2 Size { get; private set; }

        public bool IsDefined { get; private set; }

        /// <summary>Зона задана или изменена.</summary>
        public event Action Defined;

        /// <summary>Зона сброшена — например, игрок решил разметить заново.</summary>
        public event Action Cleared;

        private void Awake()
        {
            UpdateOutline();
        }

        private void Update()
        {
            if (!IsDefined || runicMatRenderer == null)
            {
                return;
            }

            bool flashingError = Time.time < _errorFlashUntil;
            Color desiredGlow = flashingError ? ErrorGlow : _targetGlow;
            Color desiredAccent = flashingError ? ErrorAccent : _targetAccent;
            float desiredSpin = flashingError ? 2.6f : _targetSpin;
            float desiredIntensity = flashingError ? 1.15f : (_targetSpin > 1.3f ? 0.95f : 0.75f);

            float t = 1f - Mathf.Exp(-7f * Time.deltaTime);
            _currentGlow = Color.Lerp(_currentGlow, desiredGlow, t);
            _currentAccent = Color.Lerp(_currentAccent, desiredAccent, t);
            _currentSpin = Mathf.Lerp(_currentSpin, desiredSpin, t);

            if (_matPropBlock == null) _matPropBlock = new MaterialPropertyBlock();
            runicMatRenderer.GetPropertyBlock(_matPropBlock);
            _matPropBlock.SetColor(GlowColorId, _currentGlow);
            _matPropBlock.SetColor(AccentColorId, _currentAccent);
            _matPropBlock.SetFloat(SpinSpeedId, _currentSpin);
            _matPropBlock.SetFloat(IntensityId, desiredIntensity);
            runicMatRenderer.SetPropertyBlock(_matPropBlock);
        }

        /// <summary>Меняет цвет и скорость вращения рунического круга (например, изумрудный при собранных ингредиентах).</summary>
        public void SetMatState(Color glow, Color accent, float spinSpeed)
        {
            _targetGlow = glow;
            _targetAccent = accent;
            _targetSpin = spinSpeed;
        }

        /// <summary>Краткая алая вспышка рунического круга при ошибке крафта.</summary>
        public void FlashError(float duration = 0.7f)
        {
            _errorFlashUntil = Time.time + duration;
        }

        public void Define(Pose pose, Vector2 size)
        {
            ClearSpatialAnchor();
            transform.SetPositionAndRotation(pose.position, pose.rotation);
            Size = size;
            IsDefined = true;
            AttachSpatialAnchor();
            UpdateOutline();
            Defined?.Invoke();
        }

        public void Clear()
        {
            if (!IsDefined)
            {
                return;
            }

            IsDefined = false;
            ClearSpatialAnchor();
            UpdateOutline();
            Cleared?.Invoke();
        }

        private void AttachSpatialAnchor()
        {
            // Пространственный якорь Meta Quest фиксирует позу верстака в реальной комнате
            // (устраняет дрейф при ручной разметке стола, когда MRUK не используется).
            if (Application.isEditor || !Application.isPlaying)
            {
                return;
            }

            _spatialAnchor = gameObject.AddComponent<OVRSpatialAnchor>();
        }

        private void ClearSpatialAnchor()
        {
            if (_spatialAnchor != null)
            {
                Destroy(_spatialAnchor);
                _spatialAnchor = null;
            }
        }

        /// <summary>
        /// Точка в координатах зоны: x вдоль ширины, y вглубь стола — так
        /// руна лежит перед игроком как на листе бумаги. Плюс расстояние
        /// от точки до плоскости стола.
        /// </summary>
        public bool TryProject(Vector3 worldPoint, out Vector2 planePoint, out float distanceToPlane)
        {
            planePoint = Vector2.zero;
            distanceToPlane = float.MaxValue;

            if (!IsDefined)
            {
                return false;
            }

            Vector3 local = transform.InverseTransformPoint(worldPoint);
            distanceToPlane = Mathf.Abs(local.y);
            planePoint = new Vector2(local.x, local.z);
            return true;
        }

        /// <summary>
        /// Находится ли точка над рабочей зоной — по ней решаем, оставить
        /// отпущенный предмет на верстаке или вернуть его в лавку. Высота
        /// учитывается с запасом: рука держит предмет над столешницей.
        /// </summary>
        public bool Contains(Vector3 worldPoint, out Vector2 planePoint)
        {
            const float maxHeightAboveTable = 0.15f;

            if (!TryProject(worldPoint, out planePoint, out float distance))
            {
                return false;
            }

            return DropZone.Contains(planePoint, distance, Size, maxHeightAboveTable);
        }

        private void UpdateOutline()
        {
            if (runicMat != null)
            {
                runicMat.gameObject.SetActive(IsDefined);
                if (IsDefined)
                {
                    runicMat.localScale = new Vector3(Size.x, Size.y, 1f);
                    if (runicMatRenderer != null)
                    {
                        if (_matPropBlock == null) _matPropBlock = new MaterialPropertyBlock();
                        float aspect = Size.x / Mathf.Max(0.1f, Size.y);
                        runicMatRenderer.GetPropertyBlock(_matPropBlock);
                        _matPropBlock.SetFloat(AspectId, aspect);
                        runicMatRenderer.SetPropertyBlock(_matPropBlock);
                    }
                }
            }

            if (outline == null)
            {
                return;
            }

            outline.enabled = IsDefined;
            if (!IsDefined)
            {
                return;
            }

            float x = Size.x * 0.5f;
            float z = Size.y * 0.5f;

            outline.useWorldSpace = false;
            outline.loop = true;
            outline.positionCount = 4;
            outline.SetPosition(0, new Vector3(-x, 0f, -z));
            outline.SetPosition(1, new Vector3(x, 0f, -z));
            outline.SetPosition(2, new Vector3(x, 0f, z));
            outline.SetPosition(3, new Vector3(-x, 0f, z));
        }
    }
}
