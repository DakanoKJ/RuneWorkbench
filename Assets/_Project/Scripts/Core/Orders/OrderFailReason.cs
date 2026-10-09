namespace RuneWorkbench.Core.Orders
{
    /// <summary>Почему заказ провален.</summary>
    public enum OrderFailReason
    {
        /// <summary>Истекло время заказа.</summary>
        Timeout = 0,

        /// <summary>Игрок собрал не то или начертил не ту руну.</summary>
        FailedCraft = 1
    }
}
