using System;
using Meta.XR.MRUtilityKit;
using UnityEngine;

namespace RuneWorkbench.MR
{
    /// <summary>
    /// Мост к MRUK: ждёт, пока комната загрузится, находит стол и сообщает
    /// остальному MR-коду, что можно работать. Спавнер и черчение рун
    /// обращаются сюда, а не к MRUK напрямую — так проще заменить источник
    /// данных о комнате (устройство, симулятор, сохранённый JSON).
    /// </summary>
    public sealed class RoomSurfaces : MonoBehaviour
    {
        private const float SceneLoadTimeout = 10f;

        /// <summary>Комната готова, стол найден (или не найден — см. HasWorkbench).</summary>
        public event Action RoomReady;

        public MRUKRoom Room { get; private set; }

        /// <summary>Анкер самого большого стола — к нему привязывается верстак.</summary>
        public MRUKAnchor WorkbenchAnchor { get; private set; }

        public bool HasWorkbench
        {
            get { return WorkbenchAnchor != null; }
        }

        public bool IsReady { get; private set; }

        private void Start()
        {
            if (MRUK.Instance == null)
            {
                Debug.LogError("В сцене нет MRUK — пересоберите MR-сцену через меню Rune Workbench", this);
                return;
            }

            MRUK.Instance.SceneLoadedEvent.AddListener(HandleSceneLoaded);
            MRUK.Instance.RoomUpdatedEvent.AddListener(HandleRoomUpdated);

            Invoke(nameof(ReportIfSceneMissing), SceneLoadTimeout);
        }

        /// <summary>
        /// Если MRUK не смог загрузить комнату, SceneLoadedEvent не приходит
        /// вовсе — без этой проверки игра просто молча стоит без предметов.
        /// </summary>
        private void ReportIfSceneMissing()
        {
            if (IsReady)
            {
                return;
            }

            Debug.LogError("Комната так и не загрузилась. На шлеме: пройдите Space Setup и разрешите приложению " +
                           "доступ к пространственным данным. Через Link: включите Settings → Beta → " +
                           "Developer Runtime Features → Spatial Data over Meta Horizon Link", this);
        }

        private void OnDestroy()
        {
            if (MRUK.Instance == null)
            {
                return;
            }

            MRUK.Instance.SceneLoadedEvent.RemoveListener(HandleSceneLoaded);
            MRUK.Instance.RoomUpdatedEvent.RemoveListener(HandleRoomUpdated);
        }

        /// <summary>
        /// Плоскость столешницы в мировых координатах. Именно на неё
        /// проецируется траектория пальца перед распознаванием руны.
        /// </summary>
        public bool TryGetWorkbenchPlane(out Plane plane, out Transform surface)
        {
            plane = default;
            surface = null;

            if (!HasWorkbench)
            {
                return false;
            }

            surface = WorkbenchAnchor.transform;

            // У анкера поверхности нормаль смотрит вдоль его оси Z.
            plane = new Plane(surface.forward, surface.position);
            return true;
        }

        /// <summary>
        /// Переводит точку из мира в координаты столешницы: x вдоль её ширины,
        /// y вдоль глубины, плюс расстояние до плоскости. Именно в этих
        /// координатах траектория пальца уходит в Dollar-1.
        /// </summary>
        public bool TryProjectOnWorkbench(Vector3 worldPoint, out Vector2 planePoint, out float distanceToPlane)
        {
            planePoint = Vector2.zero;
            distanceToPlane = float.MaxValue;

            if (!HasWorkbench)
            {
                return false;
            }

            Transform surface = WorkbenchAnchor.transform;
            Vector3 delta = worldPoint - surface.position;

            distanceToPlane = Mathf.Abs(Vector3.Dot(delta, surface.forward));
            planePoint = new Vector2(
                Vector3.Dot(delta, surface.right),
                Vector3.Dot(delta, surface.up));

            return true;
        }

        private void HandleSceneLoaded()
        {
            Room = MRUK.Instance.GetCurrentRoom();
            if (Room == null)
            {
                Debug.LogWarning("MRUK загрузил сцену, но комнаты нет. Пройдите Space Setup в шлеме", this);
                return;
            }

            WorkbenchAnchor = Room.FindLargestSurface(MRUKAnchor.SceneLabels.TABLE);
            if (WorkbenchAnchor == null)
            {
                Debug.LogWarning("В комнате не размечен стол — верстак привязать не к чему. " +
                                 "Добавьте стол в Space Setup", this);
            }

            // Имя подсказывает, какая комната пришла: с устройства или
            // запасная виртуальная из префабов MRUK (см. EditorRoomFallback).
            Debug.Log("Комната загружена: " + Room.name, this);

            IsReady = true;
            RoomReady?.Invoke();
        }

        private void HandleRoomUpdated(MRUKRoom room)
        {
            if (room != Room)
            {
                return;
            }

            WorkbenchAnchor = Room.FindLargestSurface(MRUKAnchor.SceneLabels.TABLE);
        }
    }
}
