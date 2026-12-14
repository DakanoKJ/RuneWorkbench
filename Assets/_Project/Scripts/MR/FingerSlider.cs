using System;
using TMPro;
using UnityEngine;

namespace RuneWorkbench.MR
{
    /// <summary>
    /// Тактильный 3D-ползунок в воздухе: проведите кончиком указательного пальца вдоль шкалы,
    /// чтобы плавно настроить значение от 0% до 100% (громкость эффектов, музыки и т.д.).
    /// </summary>
    public sealed class FingerSlider : MonoBehaviour
    {
        [SerializeField] private HandTips hands;
        [SerializeField] private Transform fillBar;
        [SerializeField] private Transform handle;
        [SerializeField] private TMP_Text valueLabel;

        [SerializeField] private float width = 0.24f;
        [SerializeField] private float touchHeight = 0.055f;
        [SerializeField] private float touchDepth = 0.075f;
        [SerializeField] private string labelPrefix = "Громкость";

        public float Value { get; private set; } = 0.85f;
        public event Action<float> ValueChanged;

        private float _ignoreInputUntil;

        public void BlockInputFor(float seconds)
        {
            _ignoreInputUntil = Mathf.Max(_ignoreInputUntil, Time.time + seconds);
        }

        public void SetValueWithoutNotify(float normalized)
        {
            Value = Mathf.Clamp01(normalized);
            UpdateVisuals();
        }

        private void OnEnable()
        {
            UpdateVisuals();
        }

        private void Update()
        {
            if (hands == null || Time.time < _ignoreInputUntil)
            {
                return;
            }

            var tips = hands.IndexTips;
            float halfW = width * 0.5f;

            for (int i = 0; i < tips.Count; i++)
            {
                Transform tip = tips[i];
                if (tip == null)
                {
                    continue;
                }

                Vector3 pos = tip.position;
                if (pos.sqrMagnitude < 0.0001f)
                {
                    continue;
                }

                Vector3 local = transform.InverseTransformPoint(pos);
                if (Mathf.Abs(local.x) <= halfW + 0.02f &&
                    Mathf.Abs(local.y) <= touchHeight * 0.5f &&
                    Mathf.Abs(local.z) <= touchDepth * 0.5f)
                {
                    float next = Mathf.Clamp01((local.x + halfW) / Mathf.Max(0.01f, width));
                    if (Mathf.Abs(next - Value) >= 0.015f)
                    {
                        Value = next;
                        UpdateVisuals();
                        ValueChanged?.Invoke(Value);
                    }
                    break;
                }
            }
        }

        private void UpdateVisuals()
        {
            float clamped = Mathf.Clamp01(Value);
            float halfW = width * 0.5f;

            if (fillBar != null)
            {
                Vector3 scale = fillBar.localScale;
                scale.x = Mathf.Max(0.002f, width * clamped);
                fillBar.localScale = scale;

                Vector3 pos = fillBar.localPosition;
                pos.x = -halfW + scale.x * 0.5f;
                fillBar.localPosition = pos;
            }

            if (handle != null)
            {
                Vector3 pos = handle.localPosition;
                pos.x = -halfW + width * clamped;
                handle.localPosition = pos;
            }

            if (valueLabel != null)
            {
                int pct = Mathf.RoundToInt(clamped * 100f);
                valueLabel.text = $"{labelPrefix}: {pct}%";
            }
        }
    }
}
