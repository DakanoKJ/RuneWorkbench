using UnityEngine;

namespace RuneWorkbench.Core.Data
{
    /// <summary>
    /// Параметры баланса сессии, вынесенные из кода, чтобы крутить их в редакторе.
    /// </summary>
    [CreateAssetMenu(menuName = "Rune Workbench/Game Balance", fileName = "GameBalance")]
    public sealed class GameBalanceData : ScriptableObject
    {
        [Tooltip("Сколько провалов выдерживает игрок до game over")]
        [Min(1)]
        public int startingReputation = 3;

        [Min(1)]
        public int reputationLossPerFailure = 1;

        [Tooltip("Валюта, при которой открывается финальный крафт")]
        [Min(1)]
        public int finalCraftCurrencyThreshold = 100;

        [Tooltip("Сколько выполненных заказов открывают следующий тир сложности")]
        [Min(1)]
        public int ordersPerTier = 3;

        [Tooltip("Пауза между заказами, секунды")]
        [Min(0f)]
        public float pauseBetweenOrders = 3f;
    }
}
