using System;
using System.Collections.Generic;
using UnityEngine;

namespace RuneWorkbench.MR
{
    /// <summary>
    /// Собирает траекторию руны: игрок сводит пальцы в щипок и ведёт вдоль
    /// столешницы. Точки проецируются на плоскость стола и уходят в Dollar-1
    /// ровно в том же виде, в каком их даёт мышь на отладочном стенде.
    ///
    /// Рисовать можно только у поверхности: палец дальше порога прерывает
    /// штрих. Это и физическая опора для руки, и защита от того, что
    /// случайный щипок в воздухе засчитается как попытка крафта.
    /// </summary>
    public sealed class TableStrokeInput : MonoBehaviour
    {
        [SerializeField] private RoomSurfaces room;
        [SerializeField] private HandTips hands;

        [Tooltip("Насколько близко к столешнице надо держать палец, метры")]
        [SerializeField] private float maxDistanceToSurface = 0.06f;

        [Tooltip("Минимальный шаг между точками траектории, метры")]
        [SerializeField] private float minPointDistance = 0.005f;

        [Tooltip("Короче этого штрих считается случайным касанием")]
        [SerializeField] private int minPointsToSubmit = 8;

        [SerializeField] private LineRenderer trail;

        private readonly List<Vector2> _stroke = new List<Vector2>();
        private readonly List<Vector3> _worldPoints = new List<Vector3>();

        private bool _isDrawing;

        /// <summary>Игрок закончил чертить — траектория в координатах столешницы.</summary>
        public event Action<IReadOnlyList<Vector2>> StrokeFinished;

        private void Update()
        {
            if (room == null || hands == null || !room.HasWorkbench)
            {
                return;
            }

            Vector3 tip;
            bool pinching = hands.TryGetPinch(out tip);

            if (!pinching)
            {
                FinishStroke();
                return;
            }

            Vector2 planePoint;
            float distance;
            if (!room.TryProjectOnWorkbench(tip, out planePoint, out distance) || distance > maxDistanceToSurface)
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
            }
            else if (Vector2.Distance(_stroke[_stroke.Count - 1], planePoint) < minPointDistance)
            {
                return;
            }

            _stroke.Add(planePoint);
            _worldPoints.Add(worldPoint);
            UpdateTrail();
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

            ClearTrail();
        }

        /// <summary>След за пальцем — без него непонятно, что именно ты начертил.</summary>
        private void UpdateTrail()
        {
            if (trail == null)
            {
                return;
            }

            trail.positionCount = _worldPoints.Count;
            for (int i = 0; i < _worldPoints.Count; i++)
            {
                trail.SetPosition(i, _worldPoints[i]);
            }
        }

        private void ClearTrail()
        {
            if (trail != null)
            {
                trail.positionCount = 0;
            }
        }
    }
}
