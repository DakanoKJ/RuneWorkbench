using System;
using System.Collections.Generic;
using RuneWorkbench.Core;
using RuneWorkbench.Core.Crafting;
using RuneWorkbench.Core.Data;
using RuneWorkbench.Core.Orders;
using UnityEngine;

namespace RuneWorkbench.MR
{
    /// <summary>
    /// Связывает MR-слой с игровой логикой: купленные в лавке предметы
    /// копятся на верстаке, начерченная на столе руна отправляется в сессию.
    ///
    /// Сама логика заказов остаётся платформенно независимой — этот мост
    /// единственное место, где она встречается с MRUK и руками.
    /// </summary>
    [RequireComponent(typeof(GameSession))]
    public sealed class MrGameBridge : MonoBehaviour
    {
        [SerializeField] private TableStrokeInput strokeInput;
        [SerializeField] private WorkbenchArea area;
        [SerializeField] private WorkbenchVfx vfx;
        [SerializeField] private new WorkbenchAudio audio;
        [SerializeField] private Material textMaterial;
        [SerializeField] private Material artifactMaterial;

        private readonly List<IngredientData> _workbench = new List<IngredientData>();

        private GameSession _session;
        private RecipeData _lastCompletedRecipe;

        /// <summary>Что сейчас лежит на верстаке — для UI.</summary>
        public IReadOnlyList<IngredientData> Workbench
        {
            get { return _workbench; }
        }

        private int _grabCount;

        /// <summary>Игрок держит предмет рукой — черчение рун на это время выключено.</summary>
        public bool IsGrabActive
        {
            get { return _grabCount > 0; }
        }

        /// <summary>Вызывается компонентом захвата предмета (возможны две руки).</summary>
        public void SetGrabActive(bool active)
        {
            if (active)
            {
                _grabCount++;
            }
            else
            {
                _grabCount = Mathf.Max(0, _grabCount - 1);
            }
        }

        /// <summary>
        /// Отпущенный мимо верстака предмет уходит обратно в лавку:
        /// убираем один экземпляр из набора и полностью возвращаем его цену.
        /// </summary>
        public bool RemoveFromWorkbench(IngredientData ingredient)
        {
            if (ingredient == null || !_session.IsConfigured)
            {
                return false;
            }

            int index = _workbench.LastIndexOf(ingredient);
            if (index < 0)
            {
                return false;
            }

            _workbench.RemoveAt(index);
            _session.Score.Refund(ingredient.price);
            WorkbenchChanged?.Invoke();
            audio?.PlayCoin();
            return true;
        }

        public event Action WorkbenchChanged;
        public event Action<CraftOutcome> CraftResolved;

        /// <summary>Покупка не прошла: не хватило монет или партия окончена.</summary>
        public event Action<IngredientData> PurchaseRejected;

        /// <summary>Аванс гильдии при нехватке монет на минимальный набор нового заказа (защита от софтлока).</summary>
        public event Action<int> EmergencyAdvanceGranted;

        private void Awake()
        {
            _session = GetComponent<GameSession>();
        }

        private void Start()
        {
            if (_session != null && _session.Orders != null)
            {
                _session.Orders.OrderStarted += HandleOrderStarted;
                _session.Orders.OrderCompleted += HandleOrderCompleted;
            }
        }

        private void OnEnable()
        {
            if (strokeInput != null)
            {
                strokeInput.StrokeFinished += HandleStrokeFinished;
            }

            _session.Restarted += HandleRestarted;
        }

        private void OnDisable()
        {
            if (strokeInput != null)
            {
                strokeInput.StrokeFinished -= HandleStrokeFinished;
            }

            _session.Restarted -= HandleRestarted;
        }

        private void OnDestroy()
        {
            if (_session != null && _session.Orders != null)
            {
                _session.Orders.OrderStarted -= HandleOrderStarted;
                _session.Orders.OrderCompleted -= HandleOrderCompleted;
            }
        }

        private void HandleOrderStarted(ActiveOrder order)
        {
            if (order == null || order.Recipe == null || _session == null || !_session.IsConfigured || _session.Score.IsGameOver)
            {
                return;
            }

            int recipeCost = RecipeCost(order.Recipe);
            int purchasingPower = _session.Score.Currency + WorkbenchValue();
            if (purchasingPower < recipeCost)
            {
                int deficit = recipeCost - purchasingPower;
                _session.Score.Refund(deficit);
                audio?.PlayCoin();
                EmergencyAdvanceGranted?.Invoke(deficit);
            }
        }

        private int WorkbenchValue()
        {
            int total = 0;
            for (int i = 0; i < _workbench.Count; i++)
            {
                if (_workbench[i] != null)
                {
                    total += _workbench[i].price;
                }
            }

            return total;
        }

        private static int RecipeCost(RecipeData recipe)
        {
            if (recipe == null || recipe.ingredients == null)
            {
                return 0;
            }

            int total = 0;
            for (int i = 0; i < recipe.ingredients.Count; i++)
            {
                IngredientRequirement req = recipe.ingredients[i];
                if (req.ingredient != null && req.count > 0)
                {
                    total += req.ingredient.price * req.count;
                }
            }

            return total;
        }

        private void HandleOrderCompleted(RecipeData recipe)
        {
            _lastCompletedRecipe = recipe;
        }

        public bool CanAfford(IngredientData ingredient)
        {
            return ingredient != null && _session.IsConfigured &&
                   !_session.Score.IsGameOver && _session.Score.Currency >= ingredient.price;
        }

        /// <summary>Покупка в лавке: монеты списываются, предмет ложится на верстак.</summary>
        public bool TryBuy(IngredientData ingredient)
        {
            if (ingredient == null || !_session.IsConfigured)
            {
                return false;
            }

            if (!_session.Score.TrySpend(ingredient.price))
            {
                PurchaseRejected?.Invoke(ingredient);
                return false;
            }

            _workbench.Add(ingredient);
            WorkbenchChanged?.Invoke();
            audio?.PlayPurchase();
            audio?.PlayCoin();
            return true;
        }

        /// <summary>
        /// Игрок набрал лишнего: всё с верстака уходит обратно в лавку,
        /// монеты возвращаются полностью.
        /// </summary>
        public void ReturnAll()
        {
            if (_workbench.Count == 0)
            {
                return;
            }

            int refund = 0;
            for (int i = 0; i < _workbench.Count; i++)
            {
                refund += _workbench[i].price;
            }

            _workbench.Clear();
            if (_session.IsConfigured)
            {
                _session.Score.Refund(refund);
                audio?.PlayCoin();
            }

            WorkbenchChanged?.Invoke();
        }

        /// <summary>Убирает собранное без возврата — предметы ушли в крафт.</summary>
        private void ConsumeWorkbench()
        {
            if (_workbench.Count == 0)
            {
                return;
            }

            _workbench.Clear();
            WorkbenchChanged?.Invoke();
        }

        private void HandleRestarted()
        {
            _grabCount = 0;
            _lastCompletedRecipe = null;
            ConsumeWorkbench();
            DestroyArtifacts();
        }

        private void DestroyArtifacts()
        {
            CraftedArtifact[] existing = FindObjectsByType<CraftedArtifact>(FindObjectsSortMode.None);
            for (int i = 0; i < existing.Length; i++)
            {
                if (existing[i] != null)
                {
                    Destroy(existing[i].gameObject);
                }
            }
        }

        private void SpawnCraftedArtifact(RecipeData recipe, Vector3 center)
        {
            GameObject artifactObj = new GameObject(recipe != null ? "Artifact_" + recipe.id : "CraftedArtifact");
            artifactObj.transform.position = center + Vector3.up * 0.12f;
            artifactObj.transform.rotation = Quaternion.identity;

            CraftedArtifact artifact = artifactObj.AddComponent<CraftedArtifact>();
            artifact.Initialize(recipe, this, textMaterial, artifactMaterial);
        }

        private void HandleStrokeFinished(IReadOnlyList<Vector2> stroke)
        {
            if (!_session.IsConfigured)
            {
                return;
            }

            RecipeData recipeToCraft = _session.Orders != null && _session.Orders.Current != null
                ? _session.Orders.Current.Recipe
                : _lastCompletedRecipe;

            CraftOutcome outcome = _session.SubmitStroke(stroke, _workbench);
            CraftResolved?.Invoke(outcome);

            Vector3 center = area != null ? area.transform.position : transform.position;
            switch (outcome)
            {
                case CraftOutcome.Success:
                    audio?.PlaySuccess(center);
                    vfx?.PlaySuccessCeremony(center);
                    SpawnCraftedArtifact(recipeToCraft ?? _lastCompletedRecipe, center);
                    break;
                case CraftOutcome.WrongRune:
                case CraftOutcome.WrongIngredients:
                    audio?.PlayFailure(center);
                    vfx?.PlayFailureCeremony(center);
                    break;
            }

            // Предметы тратятся только на настоящую попытку крафта. Неразборчивая
            // руна или руна в паузе между заказами ничего не стоят: собранное
            // остаётся, игрок просто повторяет.
            if (outcome != CraftOutcome.RuneNotRecognized && outcome != CraftOutcome.NoActiveOrder)
            {
                ConsumeWorkbench();
            }
        }
    }
}
