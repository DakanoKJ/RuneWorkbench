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
        [Header("Ссылки")]
        [SerializeField] private WorkbenchArea area;

        [Header("Материалы и спрайты частиц (CC0)")]
        [SerializeField] private Material particleMaterial;
        [SerializeField] private Texture2D sparkTexture;
        [SerializeField] private Texture2D burstTexture;
        [SerializeField] private Texture2D smokeTexture;

        [Header("Настройки времени")]
        [SerializeField] private float strokeFadeDuration = 0.45f;
        [SerializeField] private float successBurstDuration = 1.2f;

        [Header("Цвета магии")]
        [SerializeField] private Color strokeColor = new Color(1f, 0.48f, 0.08f, 1f);
        [SerializeField] private Color strokeGlowColor = new Color(1f, 0.55f, 0.1f, 1f);
        [SerializeField] private Color successColor = new Color(1f, 0.72f, 0.18f, 1f);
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
                _sparkParticles = CreateParticleSystem("Vfx_Sparks", strokeGlowColor, 0.012f, 0.22f, 200,
                    sparkTexture, additive: true, materialTint: new Color(1f, 0.48f, 0.04f, 1f));
                _sparkParticles.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);

                var main = _sparkParticles.main;
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.75f, 1.65f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.008f, 0.016f);
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.12f, 0.28f);
                main.gravityModifier = 1.25f;

                var shape = _sparkParticles.shape;
                shape.shapeType = ParticleSystemShapeType.Hemisphere;
                shape.radius = 0.008f;

                var col = _sparkParticles.colorOverLifetime;
                col.enabled = true;
                Gradient sparkGrad = new Gradient();
                sparkGrad.SetKeys(
                    new[]
                    {
                        new GradientColorKey(new Color(1f, 0.92f, 0.5f), 0f),
                        new GradientColorKey(new Color(1f, 0.42f, 0.02f), 0.45f),
                        new GradientColorKey(new Color(0.85f, 0.12f, 0f), 1f)
                    },
                    new[]
                    {
                        new GradientAlphaKey(1f, 0f),
                        new GradientAlphaKey(0.95f, 0.45f),
                        new GradientAlphaKey(0f, 1f)
                    });
                col.color = sparkGrad;

                var collision = _sparkParticles.collision;
                collision.enabled = true;
                collision.type = ParticleSystemCollisionType.Planes;
                collision.bounce = 0.45f;
                collision.dampen = 0.25f;
                collision.lifetimeLoss = 0.25f;
                if (area != null)
                {
                    collision.SetPlane(0, area.transform);
                }

                ParticleSystemRenderer sparkRenderer = _sparkParticles.GetComponent<ParticleSystemRenderer>();
                if (sparkRenderer != null)
                {
                    sparkRenderer.renderMode = ParticleSystemRenderMode.Stretch;
                    sparkRenderer.velocityScale = 0.065f;
                    sparkRenderer.lengthScale = 2.2f;
                }
            }

            if (_burstParticles == null)
            {
                // Используем чистое круглое свечение sparkTexture (VFX_WeldSpark.png) с вытянутым шлейфом,
                // чтобы при крафте не возникало квадратных артефактов от не-прозрачного спрайта.
                Texture2D cleanBurstTex = sparkTexture != null ? sparkTexture : burstTexture;
                _burstParticles = CreateParticleSystem("Vfx_SuccessBurst", new Color(1f, 0.78f, 0.22f, 1f), 0.024f, 0.65f, 90,
                    cleanBurstTex, additive: true, materialTint: new Color(1f, 0.65f, 0.14f, 1f));
                var main = _burstParticles.main;
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.20f, 0.55f);
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.30f, 0.65f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.014f, 0.028f);
                main.gravityModifier = 0.35f;

                var shape = _burstParticles.shape;
                shape.shapeType = ParticleSystemShapeType.Sphere;
                shape.radius = 0.06f;

                var burstCol = _burstParticles.colorOverLifetime;
                burstCol.enabled = true;
                Gradient burstGrad = new Gradient();
                burstGrad.SetKeys(
                    new[]
                    {
                        new GradientColorKey(new Color(1f, 0.94f, 0.55f), 0f),
                        new GradientColorKey(new Color(1f, 0.55f, 0.08f), 0.5f),
                        new GradientColorKey(new Color(0.9f, 0.22f, 0.02f), 1f)
                    },
                    new[]
                    {
                        new GradientAlphaKey(1f, 0f),
                        new GradientAlphaKey(0.85f, 0.5f),
                        new GradientAlphaKey(0f, 1f)
                    });
                burstCol.color = burstGrad;

                ParticleSystemRenderer burstRend = _burstParticles.GetComponent<ParticleSystemRenderer>();
                if (burstRend != null)
                {
                    burstRend.renderMode = ParticleSystemRenderMode.Stretch;
                    burstRend.velocityScale = 0.05f;
                    burstRend.lengthScale = 2.0f;
                }
            }

            if (_smokeParticles == null)
            {
                _smokeParticles = CreateParticleSystem("Vfx_SmokeBurst", new Color(0.35f, 0.35f, 0.4f, 0.75f), 0.08f, 0.7f, 35,
                    smokeTexture, additive: false, materialTint: Color.white);
                var shape = _smokeParticles.shape;
                shape.shapeType = ParticleSystemShapeType.Hemisphere;
                shape.radius = 0.06f;
            }
        }

        /// <summary>Вспышка «сварочных» искр на кончике пальца при добавлении точки штриха.</summary>
        public void EmitDrawingSpark(Vector3 worldPosition)
        {
            if (_sparkParticles == null)
            {
                return;
            }

            if (area != null && area.IsDefined)
            {
                var collision = _sparkParticles.collision;
                collision.SetPlane(0, area.transform);
                _sparkParticles.transform.rotation = area.transform.rotation * Quaternion.Euler(-90f, 0f, 0f);
            }

            _sparkParticles.transform.position = worldPosition + Vector3.up * 0.004f;
            _sparkParticles.Emit(5);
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
        public void FadeOutStroke(LineRenderer trail, System.Action onComplete, LineRenderer glowTrail = null)
        {
            if (trail == null)
            {
                if (glowTrail != null)
                {
                    glowTrail.positionCount = 0;
                }
                onComplete?.Invoke();
                return;
            }

            if (_activeFadeRoutine != null)
            {
                StopCoroutine(_activeFadeRoutine);
                trail.startColor = Color.white;
                trail.endColor = Color.white;
                trail.positionCount = 0;
                if (glowTrail != null)
                {
                    glowTrail.startColor = Color.white;
                    glowTrail.endColor = Color.white;
                    glowTrail.positionCount = 0;
                }
            }

            _activeFadeRoutine = StartCoroutine(StrokeFadeRoutine(trail, glowTrail, onComplete));
        }

        private IEnumerator StrokeFadeRoutine(LineRenderer trail, LineRenderer glowTrail, System.Action onComplete)
        {
            float elapsed = 0f;
            Color initialColor = trail.startColor;
            Color initialGlow = glowTrail != null ? glowTrail.startColor : Color.white;

            while (elapsed < strokeFadeDuration)
            {
                elapsed += Time.deltaTime;
                float alpha = Mathf.Lerp(1f, 0f, elapsed / strokeFadeDuration);
                Color currentColor = new Color(initialColor.r, initialColor.g, initialColor.b, initialColor.a * alpha);

                trail.startColor = currentColor;
                trail.endColor = currentColor;

                if (glowTrail != null)
                {
                    Color currentGlow = new Color(initialGlow.r, initialGlow.g, initialGlow.b, initialGlow.a * alpha);
                    glowTrail.startColor = currentGlow;
                    glowTrail.endColor = currentGlow;
                }

                yield return null;
            }

            trail.positionCount = 0;
            trail.startColor = initialColor;
            trail.endColor = initialColor;

            if (glowTrail != null)
            {
                glowTrail.positionCount = 0;
                glowTrail.startColor = initialGlow;
                glowTrail.endColor = initialGlow;
            }

            _activeFadeRoutine = null;
            onComplete?.Invoke();
        }

        private ParticleSystem CreateParticleSystem(string name, Color color, float size, float lifetime, int maxParticles,
            Texture2D texture, bool additive, Color materialTint)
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
            if (texture != null)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                    ?? Shader.Find("Universal Render Pipeline/Unlit");
                if (shader != null)
                {
                    mat = new Material(shader);
                    mat.SetFloat("_Surface", 1f);
                    mat.SetFloat("_Blend", additive ? 2f : 0f);
                    mat.SetFloat("_ColorMode", 0f);
                    mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                    mat.SetFloat("_DstBlend", (float)(additive
                        ? UnityEngine.Rendering.BlendMode.One
                        : UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha));
                    mat.SetFloat("_ZWrite", 0f);
                    mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
                    mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                    if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", texture);
                    if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", texture);
                    if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", materialTint);
                    mat.color = materialTint;
                }
            }
            else if (particleMaterial != null)
            {
                mat = new Material(particleMaterial);
                mat.color = color;
            }
            else
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                    ?? Shader.Find("Universal Render Pipeline/Unlit");
                if (shader != null)
                {
                    mat = new Material(shader);
                    mat.color = color;
                }
            }

            if (mat != null)
            {
                renderer.sharedMaterial = mat;
            }

            return ps;
        }
    }
}
