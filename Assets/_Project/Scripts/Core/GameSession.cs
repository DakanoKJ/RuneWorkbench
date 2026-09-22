using System.Collections.Generic;
using RuneWorkbench.Core.Common;
using RuneWorkbench.Core.Crafting;
using RuneWorkbench.Core.Data;
using RuneWorkbench.Core.Orders;
using RuneWorkbench.Core.Scoring;
using UnityEngine;

namespace RuneWorkbench.Core
{
    /// <summary>
    /// Единственный MonoBehaviour игрового цикла: собирает менеджеры, связывает
    /// их события и отдаёт им время кадра. Сама логика — обычные C#-классы,
    /// поэтому её можно гонять в тестах без сцены и без шлема.
    /// </summary>
    public sealed class GameSession : MonoBehaviour
    {
        [SerializeField] private GameBalanceData balance;
        [SerializeField] private List<RecipeData> recipes = new List<RecipeData>();

        [Header("Отладка")]
        [Tooltip("Фиксированное зерно даёт одинаковую последовательность заказов между запусками")]
        [SerializeField] private bool useFixedSeed;
        [SerializeField] private int randomSeed = 1;
        [SerializeField] private bool beginOnStart = true;

        public OrderManager Orders { get; private set; }
        public ScoreManager Score { get; private set; }
        public CraftingValidator Crafting { get; private set; }

        private void Awake()
        {
            IRandomSource random = useFixedSeed
                ? new SystemRandomSource(randomSeed)
                : (IRandomSource)new SystemRandomSource();

            Score = new ScoreManager(balance);
            Orders = new OrderManager(recipes, balance, random);
            Crafting = new CraftingValidator(Orders, Score);

            Score.GameOver += HandleGameOver;
        }

        private void Start()
        {
            if (beginOnStart)
            {
                Begin();
            }
        }

        private void Update()
        {
            if (Orders != null)
            {
                Orders.Tick(Time.deltaTime);
            }
        }

        private void OnDestroy()
        {
            if (Score != null)
            {
                Score.GameOver -= HandleGameOver;
            }
        }

        public void Begin()
        {
            Orders.Begin();
        }

        /// <summary>
        /// Точка входа для слоя MR и для отладочного UI: игрок предъявил
        /// верстаку руну и разложенные предметы.
        /// </summary>
        public CraftOutcome SubmitCraft(RuneData rune, IReadOnlyList<IngredientData> placedIngredients)
        {
            return Crafting.Submit(new CraftAttempt(rune, placedIngredients));
        }

        private void HandleGameOver()
        {
            Orders.Stop();
        }
    }
}
