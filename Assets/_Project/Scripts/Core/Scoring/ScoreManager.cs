using System;
using RuneWorkbench.Core.Data;

namespace RuneWorkbench.Core.Scoring
{
    /// <summary>
    /// Валюта, репутация и два условия конца партии: game over по нулевой
    /// репутации и разблокировка финального крафта по накопленной валюте.
    /// О том, что именно игрок сделал правильно или неправильно, не знает.
    /// </summary>
    public sealed class ScoreManager
    {
        private readonly GameBalanceData _balance;

        public event Action<int> CurrencyChanged;
        public event Action<int> ReputationChanged;
        public event Action GameOver;
        public event Action FinalCraftUnlocked;

        public int Currency { get; private set; }
        public int Reputation { get; private set; }
        public bool IsFinalCraftUnlocked { get; private set; }

        public bool IsGameOver
        {
            get { return Reputation <= 0; }
        }

        public ScoreManager(GameBalanceData balance)
        {
            if (balance == null)
            {
                throw new ArgumentNullException("balance");
            }

            _balance = balance;
            Reputation = balance.startingReputation;
        }

        public void AddCurrency(int amount)
        {
            if (amount <= 0 || IsGameOver)
            {
                return;
            }

            Currency += amount;
            CurrencyChanged?.Invoke(Currency);

            if (!IsFinalCraftUnlocked && Currency >= _balance.finalCraftCurrencyThreshold)
            {
                IsFinalCraftUnlocked = true;
                FinalCraftUnlocked?.Invoke();
            }
        }

        /// <summary>Списывает репутацию за провал заказа. На нуле — конец партии.</summary>
        public void ApplyFailure()
        {
            if (IsGameOver)
            {
                return;
            }

            Reputation = Math.Max(0, Reputation - _balance.reputationLossPerFailure);
            ReputationChanged?.Invoke(Reputation);

            if (Reputation <= 0)
            {
                GameOver?.Invoke();
            }
        }
    }
}
