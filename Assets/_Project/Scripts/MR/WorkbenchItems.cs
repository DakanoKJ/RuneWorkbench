using System.Collections.Generic;
using RuneWorkbench.Core.Data;
using TMPro;
using UnityEngine;

namespace RuneWorkbench.MR
{
    /// <summary>
    /// Показывает купленное: предметы с верстака лежат рядами у дальнего
    /// края рабочей зоны. Ближняя часть остаётся свободной для черчения рун.
    ///
    /// Только отображение: что лежит на верстаке, решает MrGameBridge, а
    /// здесь раскладка перестраивается при каждом его изменении.
    /// </summary>
    public sealed class WorkbenchItems : MonoBehaviour
    {
        private const float FallbackSize = 0.05f;

        private static readonly List<MeshFilter> MeshBuffer = new List<MeshFilter>();

        [SerializeField] private WorkbenchArea area;
        [SerializeField] private MrGameBridge bridge;

        [Header("Раскладка")]
        [Tooltip("Шаг между предметами, метры")]
        [SerializeField] private float spacing = 0.125f;

        [Tooltip("Самый большой габарит модели на верстаке, метры. Модели " +
                 "приходят в каком угодно масштабе — все подгоняются под одну ячейку")]
        [SerializeField] private float itemSize = 0.105f;

        [Tooltip("Отступ от дальнего и боковых краёв зоны, метры")]
        [SerializeField] private float edgeMargin = 0.065f;

        [Tooltip("Зазор над столешницей, чтобы предмет не мерцал, касаясь её")]
        [SerializeField] private float surfaceOffset = 0.002f;

        [Header("Подписи")]
        [Tooltip("Материал текста, который рисуется в обоих глазах. Без него подписей нет")]
        [SerializeField] private Material labelMaterial;

        [Tooltip("Зазор между верхом предмета и подписью, метры")]
        [SerializeField] private float labelGap = 0.015f;

        [Header("Запасной вид")]
        [Tooltip("Материал для ингредиентов без префаба — на отладке их обычно нет")]
        [SerializeField] private Material fallbackMaterial;

        private readonly List<(IngredientData data, GameObject obj)> _shown = new List<(IngredientData, GameObject)>();
        private readonly Dictionary<IngredientData, Stack<GameObject>> _pool = new Dictionary<IngredientData, Stack<GameObject>>();
        private readonly Dictionary<IngredientRarity, Material> _materials = new Dictionary<IngredientRarity, Material>();

        private void OnEnable()
        {
            if (area != null)
            {
                area.Defined += Rebuild;
                area.Cleared += Hide;
            }

            if (bridge != null)
            {
                bridge.WorkbenchChanged += Rebuild;
            }
        }

        private void OnDisable()
        {
            if (area != null)
            {
                area.Defined -= Rebuild;
                area.Cleared -= Hide;
            }

            if (bridge != null)
            {
                bridge.WorkbenchChanged -= Rebuild;
            }
        }

        private void OnDestroy()
        {
            foreach (Material material in _materials.Values)
            {
                Destroy(material);
            }
        }

        /// <summary>
        /// Предметов на верстаке единицы, поэтому раскладка просто строится
        /// заново целиком — так она всегда совпадает с содержимым моста.
        /// </summary>
        private void Rebuild()
        {
            Hide();

            if (area == null || !area.IsDefined || bridge == null)
            {
                return;
            }

            IReadOnlyList<IngredientData> items = bridge.Workbench;
            float usableWidth = Mathf.Max(0f, area.Size.x - edgeMargin * 2f);
            int perRow = Mathf.Max(1, Mathf.FloorToInt(usableWidth / spacing) + 1);

            for (int i = 0; i < items.Count; i++)
            {
                int row = i / perRow;
                int column = i % perRow;
                int inRow = Mathf.Min(perRow, items.Count - row * perRow);

                // Ряд центрирован по ширине зоны, следующий ряд — ближе к игроку.
                Vector3 local = new Vector3(
                    (column - (inRow - 1) * 0.5f) * spacing,
                    surfaceOffset,
                    area.Size.y * 0.5f - edgeMargin - row * spacing);

                GameObject itemObj = AcquireFromPool(items[i], area.transform.TransformPoint(local));
                _shown.Add((items[i], itemObj));
            }
        }

        private void Hide()
        {
            for (int i = 0; i < _shown.Count; i++)
            {
                var entry = _shown[i];
                if (entry.obj == null)
                {
                    continue;
                }

                entry.obj.SetActive(false);
                if (entry.data != null)
                {
                    if (!_pool.TryGetValue(entry.data, out Stack<GameObject> stack))
                    {
                        stack = new Stack<GameObject>();
                        _pool[entry.data] = stack;
                    }
                    stack.Push(entry.obj);
                }
                else
                {
                    Destroy(entry.obj);
                }
            }

            _shown.Clear();
        }

        private GameObject AcquireFromPool(IngredientData data, Vector3 position)
        {
            if (data != null && _pool.TryGetValue(data, out Stack<GameObject> stack))
            {
                while (stack.Count > 0)
                {
                    GameObject pooled = stack.Pop();
                    if (pooled != null)
                    {
                        pooled.transform.SetPositionAndRotation(position, area.transform.rotation);
                        pooled.transform.localScale = Vector3.one;
                        pooled.SetActive(true);

                        IngredientGrab grab = pooled.GetComponent<IngredientGrab>();
                        grab?.ResetFromPool(data, bridge, area);
                        return pooled;
                    }
                }
            }

            return CreateItem(data, position);
        }

        private GameObject CreateItem(IngredientData data, Vector3 position)
        {
            // Корень без масштаба: внутри сам предмет и подпись над ним,
            // чтобы размер кубика не растягивал текст.
            GameObject root = new GameObject("Item_" + data.id);
            root.transform.SetParent(transform, false);
            root.transform.SetPositionAndRotation(position, area.transform.rotation);

            GameObject visual = CreateVisual(data);
            visual.transform.SetParent(root.transform, false);
            float targetSize = itemSize * Mathf.Max(0.1f, data.visualScale);
            float height = data.prefab != null ? FitToCell(visual.transform, targetSize) : FallbackSize;

            if (data.prefab == null)
            {
                visual.transform.localPosition = Vector3.up * (FallbackSize * 0.5f);
            }

            CreateLabel(root.transform, data, height + labelGap);

            // Предмет можно взять рукой через Meta Interaction SDK. Компонент
            // сам добавит Rigidbody, коллайдер и HandGrabInteractable.
            IngredientGrab grab = root.AddComponent<IngredientGrab>();
            grab.Initialize(data, bridge, area);
            return root;
        }

        /// <summary>
        /// Вписывает модель в ячейку: самый большой габарит — targetSize, по
        /// центру ячейки, дном на столешнице. Возвращает высоту модели.
        /// Габариты считаются по сеткам в осях ячейки, а не по мировому
        /// AABB, который раздувается от поворота стола.
        /// </summary>
        private float FitToCell(Transform visual, float targetSize)
        {
            Transform cell = visual.parent;
            visual.localPosition = Vector3.zero;

            Bounds bounds = new Bounds();
            bool hasBounds = false;

            visual.GetComponentsInChildren(true, MeshBuffer);
            for (int i = 0; i < MeshBuffer.Count; i++)
            {
                Mesh mesh = MeshBuffer[i].sharedMesh;
                if (mesh == null)
                {
                    continue;
                }

                Matrix4x4 toCell = cell.worldToLocalMatrix * MeshBuffer[i].transform.localToWorldMatrix;
                Vector3 min = mesh.bounds.min;
                Vector3 max = mesh.bounds.max;

                for (int corner = 0; corner < 8; corner++)
                {
                    Vector3 local = new Vector3(
                        (corner & 1) == 0 ? min.x : max.x,
                        (corner & 2) == 0 ? min.y : max.y,
                        (corner & 4) == 0 ? min.z : max.z);
                    Vector3 point = toCell.MultiplyPoint3x4(local);

                    if (hasBounds)
                    {
                        bounds.Encapsulate(point);
                    }
                    else
                    {
                        bounds = new Bounds(point, Vector3.zero);
                        hasBounds = true;
                    }
                }
            }

            MeshBuffer.Clear();

            float largest = Mathf.Max(bounds.size.x, Mathf.Max(bounds.size.y, bounds.size.z));
            if (!hasBounds || largest <= Mathf.Epsilon)
            {
                return targetSize;
            }

            // Модель стоит в начале координат ячейки без поворота, поэтому
            // масштаб и сдвиг можно применить к уже посчитанным габаритам.
            float scale = targetSize / largest;
            visual.localScale *= scale;
            visual.localPosition = new Vector3(-bounds.center.x, -bounds.min.y, -bounds.center.z) * scale;
            return bounds.size.y * scale;
        }

        /// <summary>
        /// У ингредиента может не быть префаба — на отладке моделей ещё нет.
        /// Тогда предмет представляется цветным кубиком по редкости, чтобы
        /// механику можно было проверять до появления арта.
        /// </summary>
        private GameObject CreateVisual(IngredientData data)
        {
            if (data.prefab != null)
            {
                return Instantiate(data.prefab);
            }

            GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.name = "Visual";
            cube.transform.localScale = Vector3.one * FallbackSize;

            Collider collider = cube.GetComponent<Collider>();
            if (collider != null)
            {
                Destroy(collider);
            }

            Renderer renderer = cube.GetComponent<Renderer>();
            if (renderer != null)
            {
                renderer.sharedMaterial = MaterialFor(data.rarity);
            }

            return cube;
        }

        /// <summary>
        /// Название над предметом: по одному цвету кубика не понять, что это
        /// за ингредиент. Подпись развёрнута к игроку — так же, как вся
        /// рабочая зона.
        /// </summary>
        private void CreateLabel(Transform parent, IngredientData data, float height)
        {
            if (labelMaterial == null)
            {
                return;
            }

            GameObject labelObject = new GameObject("Label");
            labelObject.transform.SetParent(parent, false);
            labelObject.transform.localPosition = Vector3.up * height;

            // Шириной в ячейку и с переносом: длинные названия вроде
            // «Светящийся гриб» иначе наезжали бы на подпись соседа.
            // Низ прямоугольника — над предметом, текст растёт вверх.
            TextMeshPro label = labelObject.AddComponent<TextMeshPro>();
            label.fontSharedMaterial = labelMaterial;
            label.rectTransform.pivot = new Vector2(0.5f, 0f);
            label.rectTransform.sizeDelta = new Vector2(spacing - 0.005f, 0.04f);
            label.fontSize = 0.1f;
            label.alignment = TextAlignmentOptions.Bottom;
            label.textWrappingMode = TextWrappingModes.Normal;
            label.text = string.IsNullOrEmpty(data.displayName) ? data.id : data.displayName;
        }

        /// <summary>Один материал на редкость, а не на каждый кубик: раскладка часто перестраивается.</summary>
        private Material MaterialFor(IngredientRarity rarity)
        {
            Material material;
            if (_materials.TryGetValue(rarity, out material))
            {
                return material;
            }

            material = fallbackMaterial != null
                ? new Material(fallbackMaterial)
                : new Material(Shader.Find("Universal Render Pipeline/Lit"));

            material.color = RarityColor(rarity);
            _materials[rarity] = material;
            return material;
        }

        public static Color RarityColor(IngredientRarity rarity)
        {
            switch (rarity)
            {
                case IngredientRarity.Rare: return new Color(0.75f, 0.45f, 1f);
                case IngredientRarity.Uncommon: return new Color(0.4f, 0.7f, 1f);
                default: return new Color(0.55f, 0.85f, 0.5f);
            }
        }
    }
}
