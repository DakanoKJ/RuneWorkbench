using System;
using UnityEngine;

namespace RuneWorkbench.MR
{
    /// <summary>
    /// Кнопка в воздухе, которую нажимают кончиком пальца: достаточно
    /// задержать палец внутри сферы. Задержка отсекает случайные касания,
    /// когда рука просто проходит мимо.
    /// </summary>
    public sealed class FingerButton : MonoBehaviour
    {
        [SerializeField] private HandTips hands;
        [SerializeField] private Transform visual;

        [Tooltip("Радиус чувствительной сферы, метры")]
        [SerializeField] private float radius = 0.04f;

        [Tooltip("Сколько держать палец внутри, секунды")]
        [SerializeField] private float holdTime = 0.35f;

        private Vector3 _visualScale;
        private float _held;
        private bool _pressed;

        public event Action Pressed;

        private void Awake()
        {
            if (visual != null)
            {
                _visualScale = visual.localScale;
            }
        }

        private void OnEnable()
        {
            _held = 0f;
            _pressed = false;
            ShowProgress(0f);
        }

        private void Update()
        {
            if (hands == null)
            {
                return;
            }

            bool inside = false;
            var tips = hands.IndexTips;
            for (int i = 0; i < tips.Count; i++)
            {
                if ((tips[i].position - transform.position).sqrMagnitude <= radius * radius)
                {
                    inside = true;
                    break;
                }
            }

            if (!inside)
            {
                // Нажатие срабатывает один раз, повтор — только после того,
                // как палец вышел из кнопки.
                _held = 0f;
                _pressed = false;
                ShowProgress(0f);
                return;
            }

            if (_pressed)
            {
                return;
            }

            _held += Time.deltaTime;
            ShowProgress(_held / holdTime);

            if (_held >= holdTime)
            {
                _pressed = true;
                Pressed?.Invoke();
            }
        }

        /// <summary>Кнопка чуть сжимается, пока палец внутри, — видно, что нажатие идёт.</summary>
        private void ShowProgress(float progress)
        {
            if (visual != null)
            {
                visual.localScale = _visualScale * Mathf.Lerp(1f, 0.7f, Mathf.Clamp01(progress));
            }
        }
    }
}
