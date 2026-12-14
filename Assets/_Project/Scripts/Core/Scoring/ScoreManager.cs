using System;
using RuneWorkbench.Core.Data;

namespace RuneWorkbench.Core.Scoring
{
    /// <summary>
    /// Валюта, репутация и два условия конца партии: game over по нулевой
    /// репутации и разблокировка финального крафта по накопленной валюте.
    /// Валюта ещё и тратится — на ингредиенты в лавке.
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
            Currency = balance.startingCurrency;
            Reputation = balance.startingReputation;
        }

        /// <summary>Новая партия: стартовые монеты и репутация, финальный крафт снова закрыт.</summary>
        public void Reset()
        {
            Currency = _balance.startingCurrency;
            Reputation = _balance.startingReputation;
            IsFinalCraftUnlocked = false;

            CurrencyChanged?.Invoke(Currency);
            ReputationChanged?.Invoke(Reputation);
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

        /// <summary>
        /// Покупка: списывает монеты, только если их хватает. После конца
        /// партии ничего не продаётся.
        /// </summary>
        public bool TrySpend(int amount)
        {
            if (amount < 0 || IsGameOver || Currency < amount)
            {
                return false;
            }

            if (amount > 0)
            {
                Currency -= amount;
                CurrencyChanged?.Invoke(Currency);
            }

            return true;
        }

        /// <summary>
        /// Возврат за непригодившиеся покупки. Это не доход, поэтому
        /// финальный крафт от него не открывается.
        /// </summary>
        public void Refund(int amount)
        {
            if (amount <= 0)
            {
                return;
            }

            Currency += amount;
            CurrencyChanged?.Invoke(Currency);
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

        /// <summary>Восстанавливает репутацию (например, через улучшение мастерской), не выше стартового максимума.</summary>
        public bool RestoreReputation(int amount = 1)
        {
            if (amount <= 0 || IsGameOver || Reputation >= _balance.startingReputation)
            {
                return false;
            }

            Reputation = Math.Min(_balance.startingReputation, Reputation + amount);
            ReputationChanged?.Invoke(Reputation);
            return true;
        }
    }
}
