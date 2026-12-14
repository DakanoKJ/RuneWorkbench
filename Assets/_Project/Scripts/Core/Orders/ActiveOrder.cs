using RuneWorkbench.Core.Data;
using UnityEngine;

namespace RuneWorkbench.Core.Orders
{
    /// <summary>
    /// Заказ, который игрок выполняет прямо сейчас: рецепт плюс оставшееся время.
    /// </summary>
    public sealed class ActiveOrder
    {
        public RecipeData Recipe { get; }
        public float TimeLimit { get; }
        public float TimeRemaining { get; private set; }

        /// <summary>Доля оставшегося времени, 1 — заказ только начат. Для UI.</summary>
        public float NormalizedTimeRemaining
        {
            get { return TimeLimit <= 0f ? 0f : Mathf.Clamp01(TimeRemaining / TimeLimit); }
        }

        public bool IsExpired
        {
            get { return TimeRemaining <= 0f; }
        }

        public ActiveOrder(RecipeData recipe, float bonusSeconds = 0f)
        {
            Recipe = recipe;
            float total = Mathf.Max(1f, recipe.timeLimitSeconds + Mathf.Max(0f, bonusSeconds));
            TimeLimit = total;
            TimeRemaining = total;
        }

        public void AddTime(float extraSeconds)
        {
            if (extraSeconds > 0f)
            {
                TimeRemaining += extraSeconds;
            }
        }

        internal void Tick(float deltaTime)
        {
            TimeRemaining = Mathf.Max(0f, TimeRemaining - deltaTime);
        }
    }
}
