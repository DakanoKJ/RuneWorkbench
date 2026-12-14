using System;
using System.Collections.Generic;
using RuneWorkbench.Core.Common;
using RuneWorkbench.Core.Data;

namespace RuneWorkbench.Core.Orders
{
    /// <summary>
    /// Выдаёт заказы по прогрессии сложности и считает их время.
    /// Не знает ничего о том, как именно игрок крафтит — успех и провал ему
    /// сообщают снаружи (CraftingValidator), сам он решает только таймаут.
    /// </summary>
    public sealed class OrderManager
    {
        private readonly IReadOnlyList<RecipeData> _recipes;
        private readonly GameBalanceData _balance;
        private readonly IRandomSource _random;
        private readonly List<RecipeData> _candidates = new List<RecipeData>();

        private RecipeData _previousRecipe;
        private float _pauseRemaining;

        public event Action<ActiveOrder> OrderStarted;
        public event Action<RecipeData> OrderCompleted;
        public event Action<RecipeData, OrderFailReason> OrderFailed;

        public ActiveOrder Current { get; private set; }
        public bool IsRunning { get; private set; }
        public int CompletedOrders { get; private set; }

        /// <summary>Дополнительное время к каждому заказу от улучшения мастерской «Песочные часы».</summary>
        public float BonusOrderTimeSeconds { get; set; }

        /// <summary>Тир растёт только от выполненных заказов, провалы прогрессию не двигают.</summary>
        public int CurrentTier
        {
            get { return CompletedOrders / Math.Max(1, _balance.ordersPerTier); }
        }

        public OrderManager(IReadOnlyList<RecipeData> recipes, GameBalanceData balance, IRandomSource random = null)
        {
            if (recipes == null || recipes.Count == 0)
            {
                throw new ArgumentException("Список рецептов пуст — выдавать нечего", "recipes");
            }

            _recipes = recipes;
            _balance = balance != null ? balance : throw new ArgumentNullException("balance");
            _random = random ?? new SystemRandomSource();
        }

        public void Begin()
        {
            IsRunning = true;
            _pauseRemaining = 0f;
            StartNextOrder();
        }

        /// <summary>Останавливает выдачу заказов — например, по game over.</summary>
        public void Stop()
        {
            IsRunning = false;
            Current = null;
            _pauseRemaining = 0f;
        }

        /// <summary>Новая партия: прогрессия сложности с нуля. Выдачу запускает Begin.</summary>
        public void Reset()
        {
            Stop();
            CompletedOrders = 0;
            BonusOrderTimeSeconds = 0f;
            _previousRecipe = null;
        }

        public void Tick(float deltaTime)
        {
            if (!IsRunning)
            {
                return;
            }

            if (Current == null)
            {
                _pauseRemaining -= deltaTime;
                if (_pauseRemaining <= 0f)
                {
                    StartNextOrder();
                }

                return;
            }

            Current.Tick(deltaTime);
            if (Current.IsExpired)
            {
                FailCurrent(OrderFailReason.Timeout);
            }
        }

        public void CompleteCurrent()
        {
            if (Current == null)
            {
                return;
            }

            RecipeData recipe = Current.Recipe;
            Current = null;
            CompletedOrders++;
            _pauseRemaining = _balance.pauseBetweenOrders;

            OrderCompleted?.Invoke(recipe);
        }

        public void FailCurrent(OrderFailReason reason)
        {
            if (Current == null)
            {
                return;
            }

            RecipeData recipe = Current.Recipe;
            Current = null;
            _pauseRemaining = _balance.pauseBetweenOrders;

            OrderFailed?.Invoke(recipe, reason);
        }

        private void StartNextOrder()
        {
            RecipeData recipe = PickRecipe();
            if (recipe == null)
            {
                return;
            }

            _previousRecipe = recipe;
            Current = new ActiveOrder(recipe, BonusOrderTimeSeconds);

            OrderStarted?.Invoke(Current);
        }

        /// <summary>
        /// Берёт случайный рецепт из открытых тиров, стараясь не повторять
        /// предыдущий — два одинаковых заказа подряд читаются как баг.
        /// </summary>
        private RecipeData PickRecipe()
        {
            int tier = CurrentTier;

            _candidates.Clear();
            for (int i = 0; i < _recipes.Count; i++)
            {
                RecipeData recipe = _recipes[i];
                if (recipe != null && recipe.difficultyTier <= tier)
                {
                    _candidates.Add(recipe);
                }
            }

            if (_candidates.Count == 0)
            {
                return null;
            }

            if (_candidates.Count > 1)
            {
                _candidates.Remove(_previousRecipe);
            }

            return _candidates[_random.Range(0, _candidates.Count)];
        }
    }
}
