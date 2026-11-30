using System.Collections;
using System.Collections.Generic;
using RuneWorkbench.Core.Crafting;
using UnityEngine;

namespace RuneWorkbench.MR
{
    /// <summary>
    /// Визуальные эффекты (VFX) магии верстака: искры при черчении рун,
    /// золотой вихрь и вспышка при успехе крафта, темный дым при ошибке
    /// и плавное растворение нераспознанного штриха.
    ///
    /// Все системы частиц настраиваются программно в Awake, если не назначены
    /// готовые префабы — эффекты работают автономно в URP.
    /// </summary>
    public sealed class WorkbenchVfx : MonoBehaviour
    {
        [Header("Материалы")]
        [SerializeField] private Material particleMaterial;

        [Header("Настройки времени")]
        [SerializeField] private float strokeFadeDuration = 0.45f;
        [SerializeField] private float successBurstDuration = 1.2f;

        [Header("Цвета магии")]
        [SerializeField] private Color strokeColor = new Color(0.45f, 0.85f, 1f, 1f);
        [SerializeField] private Color strokeGlowColor = new Color(1f, 0.95f, 0.6f, 1f);
        [SerializeField] private Color successColor = new Color(1f, 0.85f, 0.35f, 1f);
        [SerializeField] private Color failureColor = new Color(0.9f, 0.25f, 0.2f, 1f);

        private ParticleSystem _sparkParticles;
        private ParticleSystem _burstParticles;
        private ParticleSystem _smokeParticles;

        private Coroutine _activeFadeRoutine;

        private void Awake()
        {
            EnsureParticleSystems();
        }

        private void EnsureParticleSystems()
        {
            if (_sparkParticles == null)
            {
                _sparkParticles = CreateParticleSystem("Vfx_Sparks", strokeGlowColor, 0.015f, 0.4f, 50);
            }

            if (_burstParticles == null)
            {
                _burstParticles = CreateParticleSystem("Vfx_SuccessBurst", successColor, 0.035f, successBurstDuration, 80);
                var shape = _burstParticles.shape;
                shape.shapeType = ParticleSystemShapeType.Sphere;
                shape.radius = 0.08f;
            }

            if (_smokeParticles == null)
            {
                _smokeParticles = CreateParticleSystem("Vfx_SmokeBurst", new Color(0.25f, 0.25f, 0.28f, 0.8f), 0.05f, 0.7f, 35);
                var shape = _smokeParticles.shape;
                shape.shapeType = ParticleSystemShapeType.Hemisphere;
                shape.radius = 0.06f;
            }
        }

        /// <summary>Вспышка искры на кончике пальца при добавлении точки штриха.</summary>
        public void EmitDrawingSpark(Vector3 worldPosition)
        {
            if (_sparkParticles == null)
            {
                return;
            }

            _sparkParticles.transform.position = worldPosition;
            _sparkParticles.Emit(1);
        }

        /// <summary>Праздничная церемония успешного крафта в центре верстака.</summary>
        public void PlaySuccessCeremony(Vector3 center)
        {
            if (_burstParticles == null)
            {
                return;
            }

            _burstParticles.transform.position = center + Vector3.up * 0.03f;
            _burstParticles.Emit(45);
        }

        /// <summary>Дымный хлопок осечки крафта.</summary>
        public void PlayFailureCeremony(Vector3 center)
        {
            if (_smokeParticles == null)
            {
                return;
            }

            _smokeParticles.transform.position = center + Vector3.up * 0.02f;
            _smokeParticles.Emit(25);
        }

        /// <summary>
        /// Плавное растворение штриха при нераспознанной руне вместо
        /// мгновенного исчезновения в воздухе.
        /// </summary>
        public void FadeOutStroke(LineRenderer trail, System.Action onComplete)
        {
            if (trail == null)
            {
                onComplete?.Invoke();
                return;
            }

            if (_activeFadeRoutine != null)
            {
                StopCoroutine(_activeFadeRoutine);
                trail.startColor = strokeColor;
                trail.endColor = strokeColor;
                trail.positionCount = 0;
            }

            _activeFadeRoutine = StartCoroutine(StrokeFadeRoutine(trail, onComplete));
        }

        private IEnumerator StrokeFadeRoutine(LineRenderer trail, System.Action onComplete)
        {
            float elapsed = 0f;
            Color initialColor = trail.startColor;

            while (elapsed < strokeFadeDuration)
            {
                elapsed += Time.deltaTime;
                float alpha = Mathf.Lerp(1f, 0f, elapsed / strokeFadeDuration);
                Color currentColor = new Color(initialColor.r, initialColor.g, initialColor.b, initialColor.a * alpha);

                trail.startColor = currentColor;
                trail.endColor = currentColor;
                yield return null;
            }

            trail.positionCount = 0;
            trail.startColor = initialColor;
            trail.endColor = initialColor;

            _activeFadeRoutine = null;
            onComplete?.Invoke();
        }

        private ParticleSystem CreateParticleSystem(string name, Color color, float size, float lifetime, int maxParticles)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(transform, false);

            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.startSize = size;
            main.startLifetime = lifetime;
            main.startColor = color;
            main.startSpeed = 0.25f;
            main.maxParticles = maxParticles;
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            var emission = ps.emission;
            emission.enabled = false;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.01f;

            var colorOverLifetime = ps.colorOverLifetime;
            colorOverLifetime.enabled = true;
            Gradient grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(color, 0f), new GradientColorKey(color, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
            colorOverLifetime.color = grad;

            var sizeOverLifetime = ps.sizeOverLifetime;
            sizeOverLifetime.enabled = true;
            AnimationCurve curve = new AnimationCurve();
            curve.AddKey(0f, 1f);
            curve.AddKey(1f, 0.1f);
            sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1f, curve);

            ParticleSystemRenderer renderer = go.GetComponent<ParticleSystemRenderer>();
            Material mat = null;
            if (particleMaterial != null)
            {
                mat = new Material(particleMaterial);
            }
            else
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
                if (shader == null)
                {
                    shader = Shader.Find("Universal Render Pipeline/Unlit");
                }
                if (shader != null)
                {
                    mat = new Material(shader);
                }
            }

            if (mat != null)
            {
                mat.color = color;
                renderer.sharedMaterial = mat;
            }

            return ps;
        }
    }
}
