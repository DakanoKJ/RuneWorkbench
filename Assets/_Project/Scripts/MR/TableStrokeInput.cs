using System;
using System.Collections.Generic;
using UnityEngine;

namespace RuneWorkbench.MR
{
    /// <summary>
    /// Собирает траекторию руны: игрок сводит пальцы в щипок и ведёт вдоль
    /// столешницы. Точки проецируются на плоскость рабочей зоны и уходят в Dollar-1
    /// ровно в том же виде, в каком их даёт мышь на отладочном стенде.
    ///
    /// Рисовать можно только у поверхности: палец дальше порога прерывает
    /// штрих. Это и физическая опора для руки, и защита от того, что
    /// случайный щипок в воздухе засчитается как попытка крафта.
    ///
    /// Пока игрок держит ингредиент (MrGameBridge.IsGrabActive), штрих не
    /// собирается — тот же щипок используется Interaction SDK для захвата.
    /// </summary>
    public sealed class TableStrokeInput : MonoBehaviour
    {
        [SerializeField] private WorkbenchArea area;
        [SerializeField] private HandTips hands;
        [SerializeField] private MrGameBridge bridge;
        [SerializeField] private WorkbenchVfx vfx;
        [SerializeField] private new WorkbenchAudio audio;
        [SerializeField] private WorkbenchSetup setup;

        [Tooltip("Насколько близко к столешнице надо держать палец, метры")]
        [SerializeField] private float maxDistanceToSurface = 0.06f;

        [Tooltip("Минимальный шаг между точками траектории, метры")]
        [SerializeField] private float minPointDistance = 0.005f;

        [Tooltip("Короче этого штрих считается случайным касанием")]
        [SerializeField] private int minPointsToSubmit = 8;

        [SerializeField] private LineRenderer trail;
        [SerializeField] private LineRenderer glowTrail;

        private readonly List<Vector2> _stroke = new List<Vector2>();
        private readonly List<Vector3> _worldPoints = new List<Vector3>();

        private bool _isDrawing;
        private bool _drawingWithRightHand;

        /// <summary>Чертит ли игрок руну в данный момент.</summary>
        public bool IsDrawing => _isDrawing;

        /// <summary>Игрок закончил чертить — траектория в координатах столешницы.</summary>
        public event Action<IReadOnlyList<Vector2>> StrokeFinished;

        private void Update()
        {
            if (area == null || hands == null || !area.IsDefined)
            {
                return;
            }

            // Черчение разрешено только тогда, когда верстак окончательно подтверждён и готов к игре.
            // На этапах ожидания или разметки стола штрихи не собираются.
            if (setup != null && !setup.IsReady)
            {
                if (_isDrawing)
                {
                    FinishStroke();
                }
                return;
            }

            // Пока игрок держит ингредиент, щипок не должен чертить руну.
            if (bridge != null && bridge.IsGrabActive)
            {
                FinishStroke();
                return;
            }

            Vector3 tip;
            if (!_isDrawing)
            {
                // Начинаем штрих той рукой, которая первой сделала уверенный щипок
                if (!hands.TryGetPinch(out tip, out _drawingWithRightHand))
                {
                    return;
                }
            }
            else
            {
                // Пока идёт черчение — жестко следуем только за той рукой, которая начала штрих!
                // Это предотвращает паразитный скачок штриха влево, если левая рука игрока лежит на столе.
                if (!hands.TryGetHandPinch(_drawingWithRightHand, out tip))
                {
                    FinishStroke();
                    return;
                }
            }

            Vector2 planePoint;
            float distance;
            if (!area.TryProject(tip, out planePoint, out distance) || distance > maxDistanceToSurface)
            {
                FinishStroke();
                return;
            }

            // Черчение допустимо только в пределах рабочей зоны верстака (с небольшим запасом)
            const float tableMargin = 0.04f;
            float halfWidth = area.Size.x * 0.5f + tableMargin;
            float halfDepth = area.Size.y * 0.5f + tableMargin;
            if (Mathf.Abs(planePoint.x) > halfWidth || Mathf.Abs(planePoint.y) > halfDepth)
            {
                FinishStroke();
                return;
            }

            AddPoint(planePoint, tip);
        }

        private void AddPoint(Vector2 planePoint, Vector3 worldPoint)
        {
            if (!_isDrawing)
            {
                _isDrawing = true;
                _stroke.Clear();
                _worldPoints.Clear();
                ClearTrail();
            }
            else if (Vector2.Distance(_stroke[_stroke.Count - 1], planePoint) < minPointDistance)
            {
                return;
            }

            _stroke.Add(planePoint);
            _worldPoints.Add(worldPoint);
            UpdateTrail();

            vfx?.EmitDrawingSpark(worldPoint);
            audio?.PlayStrokeSpark(worldPoint);
        }

        private void FinishStroke()
        {
            if (!_isDrawing)
            {
                return;
            }

            _isDrawing = false;

            if (_stroke.Count >= minPointsToSubmit)
            {
                StrokeFinished?.Invoke(_stroke);
            }

            if (vfx != null)
            {
                vfx.FadeOutStroke(trail, null, glowTrail);
            }
            else
            {
                ClearTrail();
            }
        }

        /// <summary>След за пальцем — без него непонятно, что именно ты начертил.</summary>
        private void UpdateTrail()
        {
            if (trail != null)
            {
                trail.positionCount = _worldPoints.Count;
                for (int i = 0; i < _worldPoints.Count; i++)
                {
                    trail.SetPosition(i, _worldPoints[i]);
                }
            }

            if (glowTrail != null)
            {
                glowTrail.positionCount = _worldPoints.Count;
                for (int i = 0; i < _worldPoints.Count; i++)
                {
                    glowTrail.SetPosition(i, _worldPoints[i]);
                }
            }
        }

        private void ClearTrail()
        {
            if (trail != null)
            {
                trail.positionCount = 0;
            }

            if (glowTrail != null)
            {
                glowTrail.positionCount = 0;
            }
        }
    }
}
