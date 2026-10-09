using System;
using UnityEngine;

namespace RuneWorkbench.Core.Data
{
    /// <summary>Сколько предметов одного типа требует рецепт.</summary>
    [Serializable]
    public struct IngredientRequirement
    {
        public IngredientData ingredient;

        [Min(1)]
        public int count;
    }
}
