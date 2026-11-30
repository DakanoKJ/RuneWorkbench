using System;
using Meta.XR.MRUtilityKit;
using UnityEngine;

namespace RuneWorkbench.MR
{
    /// <summary>
    /// Мост к MRUK: ждёт, пока комната загрузится, и находит в ней стол.
    /// Стол из Space Setup — только предложение: игрок может согласиться
    /// или разметить рабочую зону сам (см. WorkbenchSetup).
    ///
    /// Через Link комната может не прийти вовсе — тогда RoomReady так и не
    /// наступает, и игра обходится ручной разметкой.
    /// </summary>
    public sealed class RoomSurfaces : MonoBehaviour
    {
        /// <summary>Комната загружена (стол в ней может и не найтись — см. HasTable).</summary>
        public event Action RoomReady;

        public MRUKRoom Room { get; private set; }

        /// <summary>Самый большой стол комнаты — кандидат в верстак.</summary>
        public MRUKAnchor Table { get; private set; }

        public bool HasTable
        {
            get { return Table != null && Table.PlaneRect.HasValue; }
        }

        public bool IsReady { get; private set; }

        private void Start()
        {
            if (MRUK.Instance == null)
            {
                Debug.LogError("В сцене нет MRUK — пересоберите MR-сцену через меню Rune Workbench", this);
                return;
            }

            MRUK.Instance.RegisterSceneLoadedCallback(HandleSceneLoaded);
        }

        /// <summary>
        /// Зона во весь стол из MRUK, развёрнутая ближним краем к зрителю:
        /// из четырёх сторон столешницы берётся та, что ближе к нему.
        /// </summary>
        public bool TryGetTableArea(Vector3 viewerPosition, out Pose pose, out Vector2 size)
        {
            pose = default;
            size = Vector2.zero;

            if (!HasTable)
            {
                return false;
            }

            Transform surface = Table.transform;
            Rect rect = Table.PlaneRect.Value;
            Vector3 center = surface.TransformPoint(rect.center);

            // У анкера поверхности нормаль смотрит вдоль Z, а стороны
            // столешницы лежат вдоль его осей X и Y.
            Vector3 toViewer = Vector3.ProjectOnPlane(viewerPosition - center, surface.forward);
            bool viewerAlongX = Mathf.Abs(Vector3.Dot(toViewer, surface.right)) / rect.width >
                                Mathf.Abs(Vector3.Dot(toViewer, surface.up)) / rect.height;

            Vector3 depthAxis = viewerAlongX ? surface.right : surface.up;
            if (Vector3.Dot(depthAxis, toViewer) > 0f)
            {
                depthAxis = -depthAxis;
            }

            float tableWidth = viewerAlongX ? rect.height : rect.width;
            float tableDepth = viewerAlongX ? rect.width : rect.height;

            // Ограничиваем глубину зоны верстака комфортной досягаемостью рук игрока (макс. 0.55 м).
            // Если физический стол глубокий, зона верстака прижимается к ближнему краю стола,
            // чтобы предметы и доска заказов не оказывались вне досягаемости.
            float playDepth = Mathf.Clamp(tableDepth, 0.35f, 0.55f);
            float playWidth = Mathf.Clamp(tableWidth, 0.40f, 2.50f);

            // Ближний край стола: от центра в сторону игрока (-depthAxis) на половину реальной глубины стола
            Vector3 nearEdgeCenter = center - depthAxis * (tableDepth * 0.5f);
            // Центр рабочей зоны: от ближнего края вглубь стола на половину рабочей глубины
            Vector3 playCenter = nearEdgeCenter + depthAxis * (playDepth * 0.5f);

            size = new Vector2(playWidth, playDepth);
            pose = new Pose(playCenter, Quaternion.LookRotation(depthAxis, surface.forward));
            return true;
        }

        private void HandleSceneLoaded()
        {
            Room = MRUK.Instance.GetCurrentRoom();
            if (Room == null)
            {
                Debug.LogWarning("MRUK загрузил сцену, но комнаты нет — стол придётся разметить вручную", this);
                return;
            }

            Table = Room.FindLargestSurface(MRUKAnchor.SceneLabels.TABLE);
            Debug.Log("Комната загружена: " + Room.name + (HasTable ? ", стол найден" : ", стола нет"), this);

            IsReady = true;
            RoomReady?.Invoke();
        }
    }
}
