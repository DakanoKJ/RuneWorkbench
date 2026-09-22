using System.Collections.Generic;
using UnityEngine;

namespace RuneWorkbench.Core.Data
{
    /// <summary>
    /// Один заказ: что собрать, какой руной активировать, за сколько времени
    /// и какая награда. Тир сложности управляет тем, когда рецепт входит в игру.
    /// </summary>
    [CreateAssetMenu(menuName = "Rune Workbench/Recipe", fileName = "Recipe")]
    public sealed class RecipeData : ScriptableObject
    {
        public string id;
        public string displayName;

        public List<IngredientRequirement> ingredients = new List<IngredientRequirement>();
        public RuneData requiredRune;

        public Sprite resultIcon;
        public GameObject resultPrefab;

        [Min(1f)]
        public float timeLimitSeconds = 90f;

        [Min(0)]
        public int currencyReward = 10;

        [Tooltip("0 — доступен с самого начала, выше — открывается по мере выполненных заказов")]
        [Min(0)]
        public int difficultyTier;
    }
}
