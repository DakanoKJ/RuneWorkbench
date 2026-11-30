using UnityEngine;

namespace RuneWorkbench.Core.Common
{
    /// <summary>
    /// Чистая проверка, куда игрок отпустил предмет: на верстак или мимо.
    /// Вынесена в ядро, чтобы правило работало и без MR-сцены, и проверялось
    /// обычными EditMode-тестами — без шлема и без Quest Link.
    ///
    /// Точка уже переведена в локальные координаты зоны: x — вдоль ширины,
    /// y — вглубь стола. Высота допускается с запасом: предмет держат над
    /// столешницей, а не вплотную к ней.
    /// </summary>
    public static class DropZone
    {
        public static bool Contains(Vector2 localPoint, float distanceToPlane, Vector2 size, float maxHeight)
        {
            if (distanceToPlane < 0f || distanceToPlane > maxHeight)
            {
                return false;
            }

            return Mathf.Abs(localPoint.x) <= size.x * 0.5f &&
                   Mathf.Abs(localPoint.y) <= size.y * 0.5f;
        }
    }
}
