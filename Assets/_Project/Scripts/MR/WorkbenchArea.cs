using System;
using RuneWorkbench.Core.Common;
using UnityEngine;

namespace RuneWorkbench.MR
{
    /// <summary>
    /// Рабочая зона на столе: где игрок чертит руны и где лежат ингредиенты.
    /// Откуда она взялась — разметка рукой или стол из MRUK — остальному
    /// коду неважно: черчение и спавн спрашивают только эту зону.
    ///
    /// Оси зоны: Y — нормаль столешницы, X — вдоль ближнего края вправо от
    /// игрока, Z — вглубь стола от игрока. Центр объекта — центр зоны на
    /// поверхности.
    /// </summary>
    public sealed class WorkbenchArea : MonoBehaviour
    {
        [Tooltip("Контур зоны: без него игрок не видит, где верстак")]
        [SerializeField] private LineRenderer outline;

        /// <summary>Ширина (X) и глубина (Z) зоны, метры.</summary>
        public Vector2 Size { get; private set; }

        public bool IsDefined { get; private set; }

        /// <summary>Зона задана или изменена.</summary>
        public event Action Defined;

        /// <summary>Зона сброшена — например, игрок решил разметить заново.</summary>
        public event Action Cleared;

        private void Awake()
        {
            UpdateOutline();
        }

        public void Define(Pose pose, Vector2 size)
        {
            transform.SetPositionAndRotation(pose.position, pose.rotation);
            Size = size;
            IsDefined = true;
            UpdateOutline();
            Defined?.Invoke();
        }

        public void Clear()
        {
            if (!IsDefined)
            {
                return;
            }

            IsDefined = false;
            UpdateOutline();
            Cleared?.Invoke();
        }

        /// <summary>
        /// Точка в координатах зоны: x вдоль ширины, y вглубь стола — так
        /// руна лежит перед игроком как на листе бумаги. Плюс расстояние
        /// от точки до плоскости стола.
        /// </summary>
        public bool TryProject(Vector3 worldPoint, out Vector2 planePoint, out float distanceToPlane)
        {
            planePoint = Vector2.zero;
            distanceToPlane = float.MaxValue;

            if (!IsDefined)
            {
                return false;
            }

            Vector3 local = transform.InverseTransformPoint(worldPoint);
            distanceToPlane = Mathf.Abs(local.y);
            planePoint = new Vector2(local.x, local.z);
            return true;
        }

        /// <summary>
        /// Находится ли точка над рабочей зоной — по ней решаем, оставить
        /// отпущенный предмет на верстаке или вернуть его в лавку. Высота
        /// учитывается с запасом: рука держит предмет над столешницей.
        /// </summary>
        public bool Contains(Vector3 worldPoint, out Vector2 planePoint)
        {
            const float maxHeightAboveTable = 0.15f;

            if (!TryProject(worldPoint, out planePoint, out float distance))
            {
                return false;
            }

            return DropZone.Contains(planePoint, distance, Size, maxHeightAboveTable);
        }

        private void UpdateOutline()
        {
            if (outline == null)
            {
                return;
            }

            outline.enabled = IsDefined;
            if (!IsDefined)
            {
                return;
            }

            float x = Size.x * 0.5f;
            float z = Size.y * 0.5f;

            outline.useWorldSpace = false;
            outline.loop = true;
            outline.positionCount = 4;
            outline.SetPosition(0, new Vector3(-x, 0f, -z));
            outline.SetPosition(1, new Vector3(x, 0f, -z));
            outline.SetPosition(2, new Vector3(x, 0f, z));
            outline.SetPosition(3, new Vector3(-x, 0f, z));
        }
    }
}
