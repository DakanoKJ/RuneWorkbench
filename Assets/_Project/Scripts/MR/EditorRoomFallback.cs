using Meta.XR.MRUtilityKit;
using UnityEngine;

namespace RuneWorkbench.MR
{
    /// <summary>
    /// Через Quest Link шлем не всегда отдаёт комнату: настройка Spatial Data
    /// в приложении Link бывает недоступна. Чтобы в Editor всё равно было
    /// где раскладывать предметы и чертить руны, MRUK получает право
    /// подставить виртуальную комнату из своих префабов.
    ///
    /// Виртуальная комната стоит в начале координат и никак не связана с
    /// тем, где стоит игрок, поэтому после загрузки риг переносится к её
    /// столу: игрок оказывается у края столешницы лицом к ней.
    ///
    /// На устройстве компонент ничего не меняет: там комната читается
    /// напрямую, и подмена спрятала бы настоящую проблему (не пройден
    /// Space Setup, нет разрешения на пространственные данные).
    /// </summary>
    [DefaultExecutionOrder(-1000)]
    [RequireComponent(typeof(MRUK))]
    public sealed class EditorRoomFallback : MonoBehaviour
    {
        [Tooltip("На каком расстоянии от края стола оказывается игрок, метры")]
        [SerializeField] private float distanceFromEdge = 0.3f;

        private MRUK _mruk;

        // MRUK начинает грузить комнату уже в своём Awake, поэтому источник
        // данных нужно поменять раньше — отсюда отрицательный порядок.
        private void Awake()
        {
            if (!Application.isEditor)
            {
                enabled = false;
                return;
            }

            _mruk = GetComponent<MRUK>();
            if (_mruk.SceneSettings.DataSource != MRUK.SceneDataSource.Device)
            {
                return;
            }

            if (_mruk.SceneSettings.RoomPrefabs == null || _mruk.SceneSettings.RoomPrefabs.Length == 0)
            {
                Debug.LogWarning("Запасные комнаты не заданы — пересоберите MR-сцену через меню Rune Workbench", this);
                return;
            }

            _mruk.SceneSettings.DataSource = MRUK.SceneDataSource.DeviceWithPrefabFallback;
        }

        private void Start()
        {
            if (_mruk != null)
            {
                _mruk.RegisterSceneLoadedCallback(HandleSceneLoaded);
            }
        }

        private void HandleSceneLoaded()
        {
            MRUKRoom room = _mruk.GetCurrentRoom();

            // Комната с устройства совпадает с настоящей — двигать нечего.
            if (room == null || room.IsLocal)
            {
                return;
            }

            MRUKAnchor table = room.FindLargestSurface(MRUKAnchor.SceneLabels.TABLE);
            OVRCameraRig rig = FindAnyObjectByType<OVRCameraRig>();
            if (table == null || rig == null || rig.centerEyeAnchor == null)
            {
                return;
            }

            // Мировой замок MRUK держит TrackingSpace на месте в мировых
            // координатах и перебил бы перенос. Виртуальной комнате он не
            // нужен: её не к чему привязывать в реальном мире.
            _mruk.EnableWorldLock = false;

            Vector3 standPoint;
            Vector3 lookDirection;
            GetStandPoint(table, out standPoint, out lookDirection);
            MoveRig(rig.transform, rig.centerEyeAnchor, standPoint, lookDirection);

            Debug.Log("Виртуальная комната " + room.name + ": игрок перенесён к столу", this);
        }

        /// <summary>
        /// Встаём у длинной стороны стола — так до всей столешницы ближе
        /// всего дотянуться.
        /// </summary>
        private void GetStandPoint(MRUKAnchor table, out Vector3 standPoint, out Vector3 lookDirection)
        {
            Transform surface = table.transform;
            Rect rect = table.PlaneRect ?? new Rect(-0.5f, -0.5f, 1f, 1f);

            // У анкера поверхности нормаль смотрит вдоль Z, а стороны
            // столешницы лежат вдоль его осей X и Y.
            bool widthAlongX = rect.width >= rect.height;
            Vector3 acrossAxis = widthAlongX ? surface.up : surface.right;
            float halfDepth = (widthAlongX ? rect.height : rect.width) * 0.5f;

            acrossAxis = Vector3.ProjectOnPlane(acrossAxis, Vector3.up).normalized;
            Vector3 center = surface.TransformPoint(rect.center);

            standPoint = center - acrossAxis * (halfDepth + distanceFromEdge);
            lookDirection = acrossAxis;
        }

        /// <summary>
        /// Двигаем корень рига так, чтобы голова оказалась над точкой стояния
        /// и смотрела на стол. По высоте риг не трогаем: начало координат —
        /// пол, и рост игрока остаётся настоящим.
        /// </summary>
        private static void MoveRig(Transform rig, Transform head, Vector3 standPoint, Vector3 lookDirection)
        {
            Vector3 headForward = Vector3.ProjectOnPlane(head.forward, Vector3.up);
            if (headForward.sqrMagnitude < 0.0001f)
            {
                headForward = Vector3.ProjectOnPlane(rig.forward, Vector3.up);
            }

            float angle = Vector3.SignedAngle(headForward, lookDirection, Vector3.up);
            Quaternion turn = Quaternion.AngleAxis(angle, Vector3.up);

            rig.rotation = turn * rig.rotation;

            Vector3 offset = standPoint - head.position;
            offset.y = 0f;
            rig.position += offset;
        }
    }
}
