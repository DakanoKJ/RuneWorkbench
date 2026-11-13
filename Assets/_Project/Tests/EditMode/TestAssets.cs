using System.Collections.Generic;
using RuneWorkbench.Core.Common;
using RuneWorkbench.Core.Data;
using UnityEngine;

namespace RuneWorkbench.Tests
{
    /// <summary>
    /// Создаёт временные ScriptableObject для тестов и убирает их за собой.
    /// </summary>
    public sealed class TestAssets
    {
        private readonly List<Object> _created = new List<Object>();

        public GameBalanceData Balance(int reputation = 3, int ordersPerTier = 3, float pause = 0f, int finalCraftThreshold = 100,
            int startingCurrency = 0)
        {
            GameBalanceData balance = Track(ScriptableObject.CreateInstance<GameBalanceData>());
            balance.startingCurrency = startingCurrency;
            balance.startingReputation = reputation;
            balance.reputationLossPerFailure = 1;
            balance.ordersPerTier = ordersPerTier;
            balance.pauseBetweenOrders = pause;
            balance.finalCraftCurrencyThreshold = finalCraftThreshold;
            return balance;
        }

        public RuneData Rune(string id, IReadOnlyList<Vector2> stroke = null, float threshold = 0.8f,
            bool rotationInvariant = true)
        {
            RuneData rune = Track(ScriptableObject.CreateInstance<RuneData>());
            rune.id = id;
            rune.displayName = id;
            rune.recognitionThreshold = threshold;
            rune.rotationInvariant = rotationInvariant;

            if (stroke != null)
            {
                rune.strokePoints.AddRange(stroke);
            }

            return rune;
        }

        public IngredientData Ingredient(string id)
        {
            IngredientData ingredient = Track(ScriptableObject.CreateInstance<IngredientData>());
            ingredient.id = id;
            ingredient.displayName = id;
            return ingredient;
        }

        public RecipeData Recipe(string id, RuneData rune, int tier = 0, float timeLimit = 60f, int reward = 10,
            params IngredientRequirement[] requirements)
        {
            RecipeData recipe = Track(ScriptableObject.CreateInstance<RecipeData>());
            recipe.id = id;
            recipe.displayName = id;
            recipe.requiredRune = rune;
            recipe.difficultyTier = tier;
            recipe.timeLimitSeconds = timeLimit;
            recipe.currencyReward = reward;
            recipe.ingredients.AddRange(requirements);
            return recipe;
        }

        public static IngredientRequirement Need(IngredientData ingredient, int count)
        {
            return new IngredientRequirement { ingredient = ingredient, count = count };
        }

        public void Dispose()
        {
            for (int i = 0; i < _created.Count; i++)
            {
                if (_created[i] != null)
                {
                    Object.DestroyImmediate(_created[i]);
                }
            }

            _created.Clear();
        }

        private T Track<T>(T asset) where T : Object
        {
            _created.Add(asset);
            return asset;
        }
    }

    /// <summary>Случайность, возвращающая всегда первый вариант — для предсказуемых тестов.</summary>
    public sealed class FirstChoiceRandom : IRandomSource
    {
        public int Range(int minInclusive, int maxExclusive)
        {
            return minInclusive;
        }
    }
}
