namespace RuneWorkbench.Core.Crafting
{
    /// <summary>Результат попытки крафта.</summary>
    public enum CraftOutcome
    {
        Success = 0,

        /// <summary>Руна распознана, но заказу нужна другая.</summary>
        WrongRune = 1,

        /// <summary>Руна верная, но на верстаке не тот набор ингредиентов.</summary>
        WrongIngredients = 2,

        /// <summary>Крафтить нечего — активного заказа нет.</summary>
        NoActiveOrder = 3,

        /// <summary>
        /// Штрих не опознан ни как одна руна. Заказ не проваливается:
        /// неразборчивый почерк — не то же самое, что выбор не той руны.
        /// </summary>
        RuneNotRecognized = 4
    }
}
