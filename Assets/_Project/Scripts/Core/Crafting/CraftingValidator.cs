using System;
using System.Collections.Generic;
using RuneWorkbench.Core.Data;
using RuneWorkbench.Core.Orders;
using RuneWorkbench.Core.Scoring;

namespace RuneWorkbench.Core.Crafting
{
    /// <summary>
    /// Связующее звено: сверяет предъявленный крафт с текущим заказом и
    /// раздаёт последствия — награду через ScoreManager, завершение или
    /// провал заказа через OrderManager.
    /// </summary>
    public sealed class CraftingValidator
    {
        private readonly OrderManager _orders;
        private readonly ScoreManager _score;
        private readonly Dictionary<IngredientData, int> _placedCounts = new Dictionary<IngredientData, int>();

        public event Action<CraftOutcome> CraftResolved;

        public CraftingValidator(OrderManager orders, ScoreManager score)
        {
            if (orders == null)
            {
                throw new ArgumentNullException("orders");
            }

            if (score == null)
            {
                throw new ArgumentNullException("score");
            }

            _orders = orders;
            _score = score;
        }

        /// <summary>
        /// Единственная точка входа: игрок начертил руну над верстаком.
        /// Неверная попытка проваливает заказ целиком — иначе руны можно было бы
        /// перебирать, и распознавание перестало бы что-либо значить.
        /// </summary>
        public CraftOutcome Submit(CraftAttempt attempt)
        {
            ActiveOrder order = _orders.Current;
            if (order == null)
            {
                return Resolve(CraftOutcome.NoActiveOrder);
            }

            RecipeData recipe = order.Recipe;

            if (attempt.Rune == null || attempt.Rune != recipe.requiredRune)
            {
                _score.ApplyFailure();
                _orders.FailCurrent(OrderFailReason.FailedCraft);
                return Resolve(CraftOutcome.WrongRune);
            }

            if (!MatchesIngredients(recipe, attempt.PlacedIngredients))
            {
                _score.ApplyFailure();
                _orders.FailCurrent(OrderFailReason.FailedCraft);
                return Resolve(CraftOutcome.WrongIngredients);
            }

            _score.AddCurrency(recipe.currencyReward);
            _orders.CompleteCurrent();
            return Resolve(CraftOutcome.Success);
        }

        /// <summary>
        /// Набор на верстаке должен совпадать с рецептом ровно: лишний предмет
        /// — такая же ошибка, как недостающий.
        /// </summary>
        private bool MatchesIngredients(RecipeData recipe, IReadOnlyList<IngredientData> placed)
        {
            _placedCounts.Clear();
            for (int i = 0; i < placed.Count; i++)
            {
                IngredientData ingredient = placed[i];
                if (ingredient == null)
                {
                    continue;
                }

                int current;
                _placedCounts.TryGetValue(ingredient, out current);
                _placedCounts[ingredient] = current + 1;
            }

            for (int i = 0; i < recipe.ingredients.Count; i++)
            {
                IngredientRequirement requirement = recipe.ingredients[i];
                if (requirement.ingredient == null)
                {
                    continue;
                }

                int placedCount;
                if (!_placedCounts.TryGetValue(requirement.ingredient, out placedCount) || placedCount != requirement.count)
                {
                    return false;
                }

                _placedCounts.Remove(requirement.ingredient);
            }

            return _placedCounts.Count == 0;
        }

        private CraftOutcome Resolve(CraftOutcome outcome)
        {
            CraftResolved?.Invoke(outcome);
            return outcome;
        }
    }
}
