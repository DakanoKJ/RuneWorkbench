using System.Collections.Generic;
using RuneWorkbench.Core.Data;

namespace RuneWorkbench.Core.Crafting
{
    /// <summary>
    /// Что игрок предъявил верстаку: распознанная руна и предметы, лежащие
    /// на столе (по одному элементу на предмет, повторы значимы).
    /// </summary>
    public readonly struct CraftAttempt
    {
        public readonly RuneData Rune;
        public readonly IReadOnlyList<IngredientData> PlacedIngredients;

        public CraftAttempt(RuneData rune, IReadOnlyList<IngredientData> placedIngredients)
        {
            Rune = rune;
            PlacedIngredients = placedIngredients ?? new List<IngredientData>();
        }
    }
}
