using System;
using System.Collections.Generic;
using RuneWorkbench.Core.Data;
using TMPro;
using UnityEngine;

namespace RuneWorkbench.MR
{
    /// <summary>
    /// Раскладывает ингредиенты вдоль дальнего края рабочей зоны и следит,
    /// чтобы их всегда было вдоволь: подобранный предмет тут же заменяется
    /// новым в другом месте. Ближняя часть зоны остаётся для черчения рун.
    ///
    /// Подбор сейчас — касание кончиком указательного пальца. Это сознательно
    /// простая механика: она не требует настройки Interaction SDK и даёт
    /// рабочий цикл, поверх которого потом ставится полноценный hand grab.
    /// </summary>
    public sealed class IngredientSpawner : MonoBehaviour
    {
        private const float FallbackSize = 0.07f;

        [SerializeField] private WorkbenchArea area;
        [SerializeField] private HandTips hands;
        [SerializeField] private List<IngredientData> catalogue = new List<IngredientData>();

        [Header("Раскладка")]
        [Tooltip("Сколько предметов лежит на верстаке одновременно")]
        [SerializeField] private int simultaneousCount = 6;

        [Tooltip("Глубина полосы у дальнего края зоны, где лежат предметы, метры")]
        [SerializeField] private float stripDepth = 0.15f;

        [Tooltip("Отступ от края зоны, метры")]
        [SerializeField] private float edgeMargin = 0.05f;

        [Tooltip("Минимальное расстояние между предметами, метры")]
        [SerializeField] private float minSpacing = 0.1f;

        [Tooltip("Приподнять над поверхностью, чтобы предмет не утопал в столешнице")]
        [SerializeField] private float surfaceOffset = 0.04f;

        [Header("Подбор")]
        [SerializeField] private float pickupRadius = 0.07f;

        [Header("Подписи")]
        [Tooltip("Материал текста, который рисуется в обоих глазах. Без него подписей нет")]
        [SerializeField] private Material labelMaterial;

        [Tooltip("Высота подписи над центром предмета, метры")]
        [SerializeField] private float labelHeight = 0.07f;

        [Header("Запасной вид")]
        [Tooltip("Материал для ингредиентов без префаба — на отладке их обычно нет")]
        [SerializeField] private Material fallbackMaterial;

        private readonly List<IngredientPickup> _spawned = new List<IngredientPickup>();
        private readonly List<IngredientPickup> _collectedBuffer = new List<IngredientPickup>();

        /// <summary>Игрок подобрал предмет.</summary>
        public event Action<IngredientData> Collected;

        private void OnEnable()
        {
            if (area != null)
            {
                area.Cleared += Clear;
            }
        }

        private void OnDisable()
        {
            if (area != null)
            {
                area.Cleared -= Clear;
            }
        }

        private void Update()
        {
            if (_spawned.Count == 0 || hands == null)
            {
                return;
            }

            IReadOnlyList<Transform> tips = hands.IndexTips;
            if (tips.Count == 0)
            {
                return;
            }

            _collectedBuffer.Clear();
            float radiusSqr = pickupRadius * pickupRadius;

            for (int i = 0; i < _spawned.Count; i++)
            {
                IngredientPickup pickup = _spawned[i];
                if (pickup == null)
                {
                    continue;
                }

                for (int t = 0; t < tips.Count; t++)
                {
                    if ((tips[t].position - pickup.transform.position).sqrMagnitude <= radiusSqr)
                    {
                        _collectedBuffer.Add(pickup);
                        break;
                    }
                }
            }

            for (int i = 0; i < _collectedBuffer.Count; i++)
            {
                Collect(_collectedBuffer[i]);
            }
        }

        /// <summary>Убирает все предметы — зона сброшена или переразмечается.</summary>
        public void Clear()
        {
            for (int i = 0; i < _spawned.Count; i++)
            {
                if (_spawned[i] != null)
                {
                    Destroy(_spawned[i].gameObject);
                }
            }

            _spawned.Clear();
        }

        /// <summary>Доводит количество предметов на верстаке до заданного.</summary>
        public void Refill()
        {
            _spawned.RemoveAll(item => item == null);

            int attempts = 0;
            int maxAttempts = simultaneousCount * 10;

            while (_spawned.Count < simultaneousCount && attempts < maxAttempts)
            {
                attempts++;
                if (TrySpawnOne())
                {
                    continue;
                }
            }

            if (_spawned.Count < simultaneousCount)
            {
                Debug.LogWarning("Не удалось разложить все ингредиенты: рабочая зона слишком узкая", this);
            }
        }

        private void Collect(IngredientPickup pickup)
        {
            IngredientData data = pickup.Data;
            _spawned.Remove(pickup);
            Destroy(pickup.gameObject);

            Collected?.Invoke(data);
            TrySpawnOne();
        }

        private bool TrySpawnOne()
        {
            if (area == null || !area.IsDefined || catalogue.Count == 0)
            {
                return false;
            }

            Vector3 position = area.RandomPointInFarStrip(stripDepth, edgeMargin);
            if (IsTooCloseToOthers(position))
            {
                return false;
            }

            Vector3 normal = area.transform.up;

            IngredientData data = catalogue[UnityEngine.Random.Range(0, catalogue.Count)];

            // Корень без масштаба: внутри сам предмет и подпись над ним,
            // чтобы размер кубика не растягивал текст.
            GameObject root = new GameObject("Ingredient_" + data.id);
            root.transform.SetParent(transform, false);
            root.transform.SetPositionAndRotation(position + normal * surfaceOffset, area.transform.rotation);

            GameObject visual = CreateVisual(data);
            visual.transform.SetParent(root.transform, false);

            CreateLabel(root.transform, data);

            IngredientPickup pickup = root.AddComponent<IngredientPickup>();
            pickup.Bind(data);
            _spawned.Add(pickup);
            return true;
        }

        private bool IsTooCloseToOthers(Vector3 position)
        {
            float spacingSqr = minSpacing * minSpacing;
            for (int i = 0; i < _spawned.Count; i++)
            {
                if (_spawned[i] != null &&
                    (_spawned[i].transform.position - position).sqrMagnitude < spacingSqr)
                {
                    return true;
                }
            }

            return false;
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
                renderer.material = CreateFallbackMaterial(data.rarity);
            }

            return cube;
        }

        /// <summary>
        /// Название над предметом: по одному цвету кубика не понять, что это
        /// за ингредиент и нужен ли он заказу. Подпись развёрнута к игроку —
        /// так же, как вся рабочая зона.
        /// </summary>
        private void CreateLabel(Transform parent, IngredientData data)
        {
            if (labelMaterial == null)
            {
                return;
            }

            GameObject labelObject = new GameObject("Label");
            labelObject.transform.SetParent(parent, false);
            labelObject.transform.localPosition = Vector3.up * labelHeight;

            TextMeshPro label = labelObject.AddComponent<TextMeshPro>();
            label.fontSharedMaterial = labelMaterial;
            label.rectTransform.sizeDelta = new Vector2(0.14f, 0.03f);
            label.fontSize = 0.13f;
            label.alignment = TextAlignmentOptions.Center;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.text = string.IsNullOrEmpty(data.displayName) ? data.id : data.displayName;
        }

        private Material CreateFallbackMaterial(IngredientRarity rarity)
        {
            Material material = fallbackMaterial != null
                ? new Material(fallbackMaterial)
                : new Material(Shader.Find("Universal Render Pipeline/Lit"));

            material.color = RarityColor(rarity);
            return material;
        }

        private static Color RarityColor(IngredientRarity rarity)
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
