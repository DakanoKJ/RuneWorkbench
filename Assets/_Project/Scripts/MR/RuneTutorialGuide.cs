using RuneWorkbench.Core;
using RuneWorkbench.Core.Data;
using RuneWorkbench.Core.Orders;
using UnityEngine;

namespace RuneWorkbench.MR
{
    /// <summary>
    /// Обучающая голограмма руны прямо на поверхности верстака для первых двух заказов (тир 0).
    /// Мягко пульсирует поверх рунического коврика, помогая новичку сразу понять траекторию руны;
    /// скрывается во время черчения, после 2 выполненных заказов или при выключении обучения в настройках.
    /// </summary>
    public sealed class RuneTutorialGuide : MonoBehaviour
    {
        [SerializeField] private GameSession session;
        [SerializeField] private WorkbenchArea area;
        [SerializeField] private TableStrokeInput strokeInput;
        [SerializeField] private LineRenderer guideLine;

        [Tooltip("Максимальное число выполненных заказов, пока показывается обучающий контур")]
        [SerializeField] private int tutorialOrdersLimit = 2;

        [Tooltip("Размер проекции руны на столе, метры")]
        [SerializeField] private float guideSize = 0.17f;

        private RuneData _shownRune;
        private Material _guideMat;
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        private void Start()
        {
            if (guideLine != null)
            {
                guideLine.useWorldSpace = false;
                guideLine.enabled = false;
                _guideMat = guideLine.material;
            }
        }

        private void Update()
        {
            if (guideLine == null || session == null || !session.IsConfigured || area == null || !area.IsDefined)
            {
                if (guideLine != null) guideLine.enabled = false;
                return;
            }

            bool tutorialOn = GameSettingsStore.TutorialEnabled && session.Orders.CompletedOrders < tutorialOrdersLimit;
            ActiveOrder order = session.Orders.Current;
            RuneData rune = order != null && order.Recipe != null ? order.Recipe.requiredRune : null;
            bool drawing = strokeInput != null && strokeInput.IsDrawing;

            if (!tutorialOn || rune == null || rune.strokePoints.Count < 2 || drawing || session.Score.IsGameOver)
            {
                guideLine.enabled = false;
                return;
            }

            if (_shownRune != rune)
            {
                RebuildGeometry(rune);
                _shownRune = rune;
            }

            // Держим контур строго в плоскости стола, чуть ближе к игроку (свободная зона для черчения)
            Transform zone = area.transform;
            guideLine.transform.SetPositionAndRotation(
                zone.TransformPoint(new Vector3(0f, 0.0045f, -area.Size.y * 0.12f)),
                zone.rotation);
            guideLine.enabled = true;

            if (_guideMat != null)
            {
                float pulse = 0.28f + 0.22f * Mathf.Sin(Time.time * 3.2f);
                Color col = new Color(0.45f, 0.94f, 1.0f, pulse);
                if (_guideMat.HasProperty(BaseColorId))
                {
                    _guideMat.SetColor(BaseColorId, col);
                }
                else
                {
                    _guideMat.color = col;
                }
            }
        }

        private void RebuildGeometry(RuneData rune)
        {
            Vector2 min = rune.strokePoints[0];
            Vector2 max = min;
            for (int i = 1; i < rune.strokePoints.Count; i++)
            {
                min = Vector2.Min(min, rune.strokePoints[i]);
                max = Vector2.Max(max, rune.strokePoints[i]);
            }

            Vector2 center = (min + max) * 0.5f;
            float extent = Mathf.Max(0.001f, Mathf.Max(max.x - min.x, max.y - min.y));
            float scale = guideSize / extent;

            guideLine.positionCount = rune.strokePoints.Count;
            for (int i = 0; i < rune.strokePoints.Count; i++)
            {
                Vector2 pt = (rune.strokePoints[i] - center) * scale;
                // В локальных осях WorkbenchArea: X — вдоль ширины стола, Z — вглубь стола
                guideLine.SetPosition(i, new Vector3(pt.x, 0f, pt.y));
            }
        }
    }
}
