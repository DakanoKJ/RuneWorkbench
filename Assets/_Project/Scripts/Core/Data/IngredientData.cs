using UnityEngine;

namespace RuneWorkbench.Core.Data
{
    /// <summary>
    /// Один тип собираемого предмета. Ассет создаётся дизайнером, код не правится.
    /// </summary>
    [CreateAssetMenu(menuName = "Rune Workbench/Ingredient", fileName = "Ingredient")]
    public sealed class IngredientData : ScriptableObject
    {
        public string id;
        public string displayName;

        [Tooltip("Модель предмета на верстаке; без неё — цветной кубик по редкости")]
        public GameObject prefab;

        public Sprite icon;
        public IngredientRarity rarity = IngredientRarity.Common;

        [Tooltip("Масштаб модели на верстаке относительно стандартного размера ячейки")]
        [Min(0.1f)]
        public float visualScale = 1f;

        [Tooltip("Цена в лавке, монеты")]
        [Min(0)]
        public int price = 5;
    }
}
