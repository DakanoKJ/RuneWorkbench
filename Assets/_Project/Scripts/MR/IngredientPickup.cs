using RuneWorkbench.Core.Data;
using UnityEngine;

namespace RuneWorkbench.MR
{
    /// <summary>
    /// Отметка на заспавненном предмете: какой это ингредиент. Сам ничего не
    /// делает — подбор считает IngredientSpawner, чтобы не держать Update
    /// на каждом предмете в комнате.
    /// </summary>
    public sealed class IngredientPickup : MonoBehaviour
    {
        public IngredientData Data { get; private set; }

        public void Bind(IngredientData data)
        {
            Data = data;
        }
    }
}
