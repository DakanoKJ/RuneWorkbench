using System;
using UnityEngine;

namespace RuneWorkbench.MR
{
    /// <summary>
    /// Кнопка в воздухе, которую нажимают кончиком пальца: достаточно
    /// задержать палец внутри чувствительной зоны. Задержка отсекает
    /// случайные касания, когда рука просто проходит мимо.
    ///
    /// Зона — сфера для круглых кнопок или коробка для плоских: тогда
    /// жать можно в любое место таблички, а не только в её центр.
    /// </summary>
    public sealed class FingerButton : MonoBehaviour
    {
        [SerializeField] private HandTips hands;
        [SerializeField] private Transform visual;

        [Tooltip("Радиус чувствительной сферы, метры")]
        [SerializeField] private float radius = 0.04f;

        [Tooltip("Если задан — плоская кнопка: чувствительная коробка в осях кнопки " +
                 "вместо сферы. Глубина с запасом, чтобы палец засчитывался чуть перед плоскостью")]
        [SerializeField] private Vector3 box;

        [Tooltip("Сколько держать палец внутри, секунды")]
        [SerializeField] private float holdTime = 0.35f;

        [Tooltip("Требовать щипок (pinch) пальцами внутри зоны кнопки вместо простого касания. " +
                 "Исключает случайные срабатывания служебных кнопок вроде 'Переставить стол'")]
        [SerializeField] private bool requirePinch;

        public bool RequirePinch
        {
            get => requirePinch;
            set => requirePinch = value;
        }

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
            if (requirePinch)
            {
                if (hands.TryGetPinch(out Vector3 pinchTip) && Contains(pinchTip))
                {
                    inside = true;
                }
            }
            else
            {
                var tips = hands.IndexTips;
                for (int i = 0; i < tips.Count; i++)
                {
                    Transform tip = tips[i];
                    if (tip == null)
                    {
                        continue;
                    }

                    Vector3 tipPos = tip.position;
                    if (tipPos.sqrMagnitude < 0.0001f)
                    {
                        continue;
                    }

                    if (Contains(tipPos))
                    {
                        inside = true;
                        break;
                    }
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

        private bool Contains(Vector3 point)
        {
            if (box == Vector3.zero)
            {
                return (point - transform.position).sqrMagnitude <= radius * radius;
            }

            Vector3 local = transform.InverseTransformPoint(point);
            return Mathf.Abs(local.x) <= box.x * 0.5f &&
                   Mathf.Abs(local.y) <= box.y * 0.5f &&
                   Mathf.Abs(local.z) <= box.z * 0.5f;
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
