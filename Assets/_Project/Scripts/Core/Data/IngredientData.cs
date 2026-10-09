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

        [Tooltip("Префаб, который IngredientSpawner размещает на поверхностях комнаты")]
        public GameObject prefab;

        public Sprite icon;
        public IngredientRarity rarity = IngredientRarity.Common;
    }
}
