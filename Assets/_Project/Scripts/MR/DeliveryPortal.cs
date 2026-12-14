using System;
using System.Collections;
using RuneWorkbench.Core;
using RuneWorkbench.Core.Data;
using TMPro;
using UnityEngine;

namespace RuneWorkbench.MR
{
    /// <summary>
    /// Пространственный портал отправки заказов: располагается слева от верстака
    /// (зеркально лавке ингредиентов).
    ///
    /// Когда игрок подносит или бросает в портал скрафченный 3D-артефакт (CraftedArtifact),
    /// портал затягивает его в магический вихрь, воспроизводит триумфальный звук
    /// и вспышку частиц, и выплачивает бонус за доставку.
    /// </summary>
    public sealed class DeliveryPortal : MonoBehaviour
    {
        [SerializeField] private GameSession session;
        [SerializeField] private WorkbenchArea area;
        [SerializeField] private new WorkbenchAudio audio;
        [SerializeField] private WorkbenchVfx vfx;

        [Tooltip("Корень всех визуальных объектов портала")]
        [SerializeField] private Transform portalVisual;

        [Tooltip("Вращающееся кольцо портала")]
        [SerializeField] private Transform swirlRing;

        [SerializeField] private TMP_Text portalLabel;

        [Tooltip("Всплеск золотых 3D-монет из портала в момент сдачи артефакта")]
        [SerializeField] private ParticleSystem deliverySplash;

        [Header("Размещение относительно зоны")]
        [Tooltip("Отступ от левого края зоны, метры")]
        [SerializeField] private float sideOffset = 0.2f;

        [Tooltip("Отступ вглубь зоны, метры")]
        [SerializeField] private float depthOffset = 0.12f;

        [Tooltip("Поворот портала к игроку, градусы")]
        [SerializeField] private float turnToPlayer = 35f;

        [Tooltip("Радиус срабатывания захвата артефакта, метры")]
        [SerializeField] private float triggerRadius = 0.17f;

        public event Action<RecipeData, int> ArtifactDelivered;

        /// <summary>Активно ли улучшение «Магнитный вихрь» (увеличенный захват и доводка броска).</summary>
        public bool HasMagneticBoost { get; private set; }

        private static readonly int PulseId = Shader.PropertyToID("_Pulse");

        private bool _subscribed;
        private Vector3 _baseSwirlScale = Vector3.one;
        private float _baseTriggerRadius;
        private Renderer _portalRenderer;
        private MaterialPropertyBlock _portalPropBlock;
        private AudioSource _humSource;
        private float _pulseValue;
        private float _appliedPulse = -1f;

        public void EnableMagneticBoost()
        {
            HasMagneticBoost = true;
            triggerRadius = Mathf.Max(_baseTriggerRadius, 0.17f) * 1.55f;
        }

        private void Awake()
        {
            _baseTriggerRadius = triggerRadius;
            SetupPortalHumAudio();
        }

        private void Start()
        {
            if (session == null || !session.IsConfigured)
            {
                enabled = false;
                SetVisible(false);
                return;
            }

            if (swirlRing != null)
            {
                _baseSwirlScale = swirlRing.localScale;
                _portalRenderer = swirlRing.GetComponentInChildren<Renderer>(true);
                _portalPropBlock = new MaterialPropertyBlock();
            }

            if (area != null)
            {
                area.Defined += HandleAreaDefined;
                area.Cleared += HandleAreaCleared;
            }

            session.Restarted += HandleSessionRestarted;

            _subscribed = true;
            BindCoinTablePlane();
            SetVisible(area != null && area.IsDefined);
        }

        private void OnDestroy()
        {
            if (!_subscribed)
            {
                return;
            }

            if (area != null)
            {
                area.Defined -= HandleAreaDefined;
                area.Cleared -= HandleAreaCleared;
            }

            if (session != null)
            {
                session.Restarted -= HandleSessionRestarted;
            }
        }

        private void HandleSessionRestarted()
        {
            HasMagneticBoost = false;
            triggerRadius = _baseTriggerRadius;
        }

        private void Update()
        {
            if (portalVisual == null || !portalVisual.gameObject.activeSelf)
            {
                if (_humSource != null && _humSource.isPlaying)
                {
                    _humSource.Pause();
                }
                return;
            }

            // Мягкое «дыхание» живого портала (сам вихрь крутится в шейдере BlueVortexPortal)
            if (swirlRing != null)
            {
                float breathe = 1f + Mathf.Sin(Time.time * 2.2f) * 0.03f + _pulseValue * 0.08f;
                swirlRing.localScale = _baseSwirlScale * breathe;
            }

            float targetPulse = IsAnyArtifactClose() ? 0.65f : 0f;
            _pulseValue = Mathf.MoveTowards(_pulseValue, targetPulse, Time.deltaTime * 2.5f);
            if (_portalRenderer != null && Mathf.Abs(_pulseValue - _appliedPulse) > 0.002f)
            {
                _appliedPulse = _pulseValue;
                _portalRenderer.GetPropertyBlock(_portalPropBlock);
                _portalPropBlock.SetFloat(PulseId, _pulseValue);
                _portalRenderer.SetPropertyBlock(_portalPropBlock);
            }

            UpdatePortalHum();
            CheckForArtifacts();
        }

        private bool IsAnyArtifactClose()
        {
            Vector3 center = swirlRing != null ? swirlRing.position : transform.position;
            float nearRadiusSqr = (triggerRadius * 2.2f) * (triggerRadius * 2.2f);
            var artifacts = CraftedArtifact.ActiveArtifacts;
            for (int i = 0; i < artifacts.Count; i++)
            {
                CraftedArtifact artifact = artifacts[i];
                if (artifact != null && !artifact.IsBeingDelivered &&
                    (artifact.transform.position - center).sqrMagnitude <= nearRadiusSqr)
                {
                    return true;
                }
            }

            return false;
        }

        private void CheckForArtifacts()
        {
            Vector3 center = swirlRing != null ? swirlRing.position : transform.position;
            float radiusSqr = triggerRadius * triggerRadius;

            var artifacts = CraftedArtifact.ActiveArtifacts;
            for (int i = 0; i < artifacts.Count; i++)
            {
                CraftedArtifact artifact = artifacts[i];
                if (artifact == null || artifact.IsBeingDelivered)
                {
                    continue;
                }

                if ((artifact.transform.position - center).sqrMagnitude <= radiusSqr)
                {
                    StartCoroutine(AbsorbArtifactRoutine(artifact, center));
                    break;
                }
            }
        }

        private IEnumerator AbsorbArtifactRoutine(CraftedArtifact artifact, Vector3 portalCenter)
        {
            artifact.IsBeingDelivered = true;

            Rigidbody body = artifact.GetComponent<Rigidbody>();
            if (body != null)
            {
                body.isKinematic = true;
            }

            float duration = 0.35f;
            float elapsed = 0f;
            Vector3 startPos = artifact.transform.position;
            Vector3 startScale = artifact.transform.localScale;

            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / duration);

                if (artifact != null)
                {
                    artifact.transform.position = Vector3.Lerp(startPos, portalCenter, t);
                    artifact.transform.localScale = Vector3.Lerp(startScale, Vector3.zero, t);
                }

                yield return null;
            }

            if (artifact == null)
            {
                yield break;
            }

            RecipeData deliveredRecipe = artifact.Recipe;
            Destroy(artifact.gameObject);

            // Эффекты и звуки успешной доставки: из портала вылетает горсть золотых 3D-монет с каскадным звоном
            audio?.PlaySuccess(portalCenter);
            audio?.PlayCoinCascade(portalCenter);
            EmitCoinSplash(portalCenter);

            // Награда за физическую доставку артефакта клиенту
            int bonus = deliveredRecipe != null ? Mathf.Max(5, deliveredRecipe.currencyReward / 2) : 10;
            if (session != null && session.IsConfigured)
            {
                session.Score.AddCurrency(bonus);
            }

            ArtifactDelivered?.Invoke(deliveredRecipe, bonus);
        }

        private void EmitCoinSplash(Vector3 portalCenter)
        {
            if (deliverySplash == null)
            {
                return;
            }

            BindCoinTablePlane();
            Vector3 portalFront = swirlRing != null ? -swirlRing.forward : -transform.forward;
            Vector3 emitOrigin = portalCenter + portalFront * 0.03f;

            if (area != null && area.IsDefined)
            {
                Transform zone = area.transform;
                float targetX = -area.Size.x * 0.5f + Mathf.Min(0.18f, area.Size.x * 0.48f);
                float targetZ = -area.Size.y * 0.5f + Mathf.Clamp(depthOffset + 0.04f, 0.08f, area.Size.y * 0.55f);
                Vector3 benchTarget = zone.TransformPoint(new Vector3(targetX, 0f, targetZ));
                Vector3 tableUp = zone.up;
                Vector3 horizToBench = Vector3.ProjectOnPlane(benchTarget - emitOrigin, tableUp);
                Vector3 horizFront = Vector3.ProjectOnPlane(portalFront, tableUp);
                Vector3 horizDir = horizToBench.sqrMagnitude > 0.0004f
                    ? horizToBench.normalized
                    : (horizFront.sqrMagnitude > 0.0004f ? horizFront.normalized : portalFront);
                if (horizFront.sqrMagnitude > 0.0004f && Vector3.Dot(horizDir, horizFront.normalized) < 0.25f)
                {
                    horizDir = Vector3.Slerp(horizFront.normalized, horizDir, 0.5f).normalized;
                }

                const float elevationRad = 32f * Mathf.Deg2Rad;
                Vector3 launchDir = (horizDir * Mathf.Cos(elevationRad) + tableUp * Mathf.Sin(elevationRad)).normalized;
                deliverySplash.transform.SetPositionAndRotation(emitOrigin, Quaternion.LookRotation(launchDir, tableUp));
            }
            else
            {
                deliverySplash.transform.position = emitOrigin;
            }

            deliverySplash.Emit(14);
        }

        private void HandleAreaDefined()
        {
            Transform zone = area.transform;
            Vector3 local = new Vector3(-area.Size.x * 0.5f - sideOffset, 0.08f, -area.Size.y * 0.5f + depthOffset);
            transform.SetPositionAndRotation(zone.TransformPoint(local), zone.rotation * Quaternion.Euler(0f, -turnToPlayer, 0f));

            BindCoinTablePlane();
            SetVisible(true);
        }

        private void BindCoinTablePlane()
        {
            if (deliverySplash == null)
            {
                return;
            }

            var collision = deliverySplash.collision;
            collision.enabled = true;
            collision.type = ParticleSystemCollisionType.Planes;
            collision.radiusScale = 0.026f;
            if (area != null)
            {
                collision.SetPlane(0, area.transform);
            }
        }

        private void SetupPortalHumAudio()
        {
            GameObject humObj = new GameObject("PortalHumEmitter");
            humObj.transform.SetParent(transform, false);
            humObj.transform.localPosition = new Vector3(0f, 0.19f, 0f);
            _humSource = humObj.AddComponent<AudioSource>();
            _humSource.playOnAwake = false;
            _humSource.loop = true;
            _humSource.spatialBlend = 1f;
            _humSource.rolloffMode = AudioRolloffMode.Linear;
            _humSource.minDistance = 0.25f;
            _humSource.maxDistance = 2.4f;
            _humSource.volume = 0.08f;
            _humSource.clip = GeneratePortalHumClip();
        }

        private void UpdatePortalHum()
        {
            if (_humSource == null)
            {
                return;
            }

            bool muted = audio != null && audio.IsMuted;
            float sfxScale = audio != null ? audio.SfxVolume : 0.85f;
            _humSource.mute = muted;

            if (!muted && !_humSource.isPlaying)
            {
                _humSource.Play();
            }

            float targetVol = (0.06f + _pulseValue * 0.22f) * sfxScale;
            _humSource.volume = Mathf.Lerp(_humSource.volume, targetVol, Time.deltaTime * 5f);
            _humSource.pitch = Mathf.Lerp(_humSource.pitch, 0.96f + _pulseValue * 0.28f, Time.deltaTime * 5f);
        }

        /// <summary>Мягкий бесшовный 2-секундный магический гул портала (синтезируется один раз в памяти).</summary>
        private static AudioClip GeneratePortalHumClip()
        {
            const int sr = 22050;
            const float duration = 2.0f;
            int samplesCount = Mathf.FloorToInt(sr * duration);
            float[] data = new float[samplesCount];

            // Кратные 0.5 Гц частоты дают идеально бесшовный цикл без щелчков
            for (int i = 0; i < samplesCount; i++)
            {
                float t = i / (float)sr;
                float mod = 0.78f + 0.22f * Mathf.Sin(2f * Mathf.PI * 1.5f * t);
                float w1 = Mathf.Sin(2f * Mathf.PI * 110f * t) * 0.45f;
                float w2 = Mathf.Sin(2f * Mathf.PI * 165f * t) * 0.28f;
                float w3 = Mathf.Sin(2f * Mathf.PI * 220.5f * t) * 0.16f;
                float w4 = Mathf.Sin(2f * Mathf.PI * 330f * t) * 0.08f * mod;
                data[i] = (w1 + w2 + w3 + w4) * mod * 0.35f;
            }

            AudioClip clip = AudioClip.Create("Generated_PortalHum", samplesCount, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private void HandleAreaCleared()
        {
            SetVisible(false);
        }

        private void SetVisible(bool visible)
        {
            if (portalVisual != null)
            {
                portalVisual.gameObject.SetActive(visible);
            }
        }
    }
}
