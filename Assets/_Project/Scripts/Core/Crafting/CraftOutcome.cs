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
        NoActiveOrder = 3
    }
}
