using System;
using System.Collections.Generic;
using RuneWorkbench.Core.Common;
using RuneWorkbench.Core.Crafting;
using RuneWorkbench.Core.Data;
using RuneWorkbench.Core.Orders;
using RuneWorkbench.Core.Runes;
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
        [SerializeField] private List<RuneData> runes = new List<RuneData>();

        [Header("Отладка")]
        [Tooltip("Фиксированное зерно даёт одинаковую последовательность заказов между запусками")]
        [SerializeField] private bool useFixedSeed;
        [SerializeField] private int randomSeed = 1;
        [SerializeField] private bool beginOnStart = true;

        public OrderManager Orders { get; private set; }
        public ScoreManager Score { get; private set; }
        public CraftingValidator Crafting { get; private set; }
        public RuneRecognizer Recognizer { get; private set; }

        /// <summary>Сессия не настроена — работать нечем, но и падать каскадом незачем.</summary>
        public bool IsConfigured
        {
            get { return Orders != null; }
        }

        /// <summary>Партия началась заново — MR-слою пора убрать всё со стола.</summary>
        public event Action Restarted;

        private void Awake()
        {
            if (IsConfigured)
            {
                return;
            }

            if (balance == null || recipes.Count == 0)
            {
                Debug.LogErrorFormat(this,
                    "GameSession на объекте {0} не настроена: {1}. Соберите стенд через меню Rune Workbench",
                    name,
                    balance == null ? "не задан GameBalanceData" : "пуст список рецептов");
                return;
            }

            IRandomSource random = useFixedSeed
                ? new SystemRandomSource(randomSeed)
                : (IRandomSource)new SystemRandomSource();

            Configure(balance, recipes, runes, random);
        }

        /// <summary>
        /// Конфигурирует менеджеры сессии. Доступен как из Awake, так и для
        /// прямого вызова из EditMode-тестов без привязки к инспектору.
        /// </summary>
        public void Configure(GameBalanceData balanceData, IReadOnlyList<RecipeData> recipeList, IReadOnlyList<RuneData> runeList, IRandomSource random = null)
        {
            balance = balanceData;
            recipes = recipeList != null ? new List<RecipeData>(recipeList) : new List<RecipeData>();
            runes = runeList != null ? new List<RuneData>(runeList) : new List<RuneData>();

            Score = new ScoreManager(balance);
            Orders = new OrderManager(recipes, balance, random ?? (useFixedSeed ? new SystemRandomSource(randomSeed) : (IRandomSource)new SystemRandomSource()));
            Crafting = new CraftingValidator(Orders, Score);
            Recognizer = new RuneRecognizer(runes);

            Score.GameOver += HandleGameOver;
            Orders.OrderFailed += HandleOrderFailed;
        }

        private void Start()
        {
            if (beginOnStart)
            {
                Begin();
            }
        }

        /// <summary>
        /// Время заказа стоит — например, пока игрок переставляет верстак.
        /// Сам заказ при этом не сбрасывается.
        /// </summary>
        public bool IsPaused { get; set; }

        private void Update()
        {
            if (Orders != null && !IsPaused)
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

            if (Orders != null)
            {
                Orders.OrderFailed -= HandleOrderFailed;
            }
        }

        private void HandleOrderFailed(RecipeData recipe, OrderFailReason reason)
        {
            if (reason == OrderFailReason.Timeout)
            {
                Score?.ApplyFailure();
            }
        }

        public void Begin()
        {
            if (IsConfigured)
            {
                Orders.Begin();
            }
        }

        /// <summary>
        /// Новая партия после game over (или в любой момент): монеты,
        /// репутация и прогрессия сложности — с нуля, и сразу первый заказ.
        /// </summary>
        public void Restart()
        {
            if (!IsConfigured)
            {
                return;
            }

            Score.Reset();
            Orders.Reset();
            IsPaused = false;
            Restarted?.Invoke();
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

        /// <summary>
        /// Полный путь крафта: траектория пальца на плоскости стола сначала
        /// распознаётся, потом сверяется с заказом. Нераспознанный штрих не
        /// доходит до валидатора и заказ не проваливает — игрок просто
        /// начертил неразборчиво и может повторить.
        /// </summary>
        public CraftOutcome SubmitStroke(IReadOnlyList<Vector2> stroke, IReadOnlyList<IngredientData> placedIngredients)
        {
            RuneRecognitionResult recognition = Recognizer.Recognize(stroke);
            if (!recognition.IsRecognized)
            {
                return CraftOutcome.RuneNotRecognized;
            }

            return SubmitCraft(recognition.Rune, placedIngredients);
        }

        private void HandleGameOver()
        {
            Orders.Stop();
        }
    }
}
