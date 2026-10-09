using System.Collections.Generic;
using UnityEngine;

namespace RuneWorkbench.Core.Data
{
    /// <summary>
    /// Один символ руны: эталонная траектория и порог, с которого Dollar-1
    /// считает нарисованное этой руной.
    /// </summary>
    [CreateAssetMenu(menuName = "Rune Workbench/Rune", fileName = "Rune")]
    public sealed class RuneData : ScriptableObject
    {
        public string id;
        public string displayName;

        [Tooltip("Эталон в координатах плоскости стола. Записывается утилитой RuneRecorder")]
        public List<Vector2> strokePoints = new List<Vector2>();

        [Tooltip("Минимальная оценка схожести Dollar-1, при которой руна считается распознанной")]
        [Range(0f, 1f)]
        public float recognitionThreshold = 0.8f;

        [Tooltip("Руну можно чертить под любым углом к столу. Снять галочку, если " +
                 "ориентация руны важна и повёрнутый вариант должен считаться другим символом")]
        public bool rotationInvariant = true;
    }
}
