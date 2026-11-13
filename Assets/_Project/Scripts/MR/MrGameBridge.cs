using System;
using System.Collections.Generic;
using RuneWorkbench.Core;
using RuneWorkbench.Core.Crafting;
using RuneWorkbench.Core.Data;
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

        private readonly List<IngredientData> _workbench = new List<IngredientData>();

        private GameSession _session;

        /// <summary>Что сейчас лежит на верстаке — для UI.</summary>
        public IReadOnlyList<IngredientData> Workbench
        {
            get { return _workbench; }
        }

        public event Action WorkbenchChanged;
        public event Action<CraftOutcome> CraftResolved;

        /// <summary>Покупка не прошла: не хватило монет или партия окончена.</summary>
        public event Action<IngredientData> PurchaseRejected;

        private void Awake()
        {
            _session = GetComponent<GameSession>();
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
            ConsumeWorkbench();
        }

        private void HandleStrokeFinished(IReadOnlyList<Vector2> stroke)
        {
            if (!_session.IsConfigured)
            {
                return;
            }

            CraftOutcome outcome = _session.SubmitStroke(stroke, _workbench);
            CraftResolved?.Invoke(outcome);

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
