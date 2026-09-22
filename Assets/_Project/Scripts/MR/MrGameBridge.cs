using System;
using System.Collections.Generic;
using RuneWorkbench.Core;
using RuneWorkbench.Core.Crafting;
using RuneWorkbench.Core.Data;
using UnityEngine;

namespace RuneWorkbench.MR
{
    /// <summary>
    /// Связывает MR-слой с игровой логикой: подобранные в комнате предметы
    /// копятся на верстаке, начерченная на столе руна отправляется в сессию.
    ///
    /// Сама логика заказов остаётся платформенно независимой — этот мост
    /// единственное место, где она встречается с MRUK и руками.
    /// </summary>
    [RequireComponent(typeof(GameSession))]
    public sealed class MrGameBridge : MonoBehaviour
    {
        [SerializeField] private IngredientSpawner spawner;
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

        private void Awake()
        {
            _session = GetComponent<GameSession>();
        }

        private void OnEnable()
        {
            if (spawner != null)
            {
                spawner.Collected += HandleIngredientCollected;
            }

            if (strokeInput != null)
            {
                strokeInput.StrokeFinished += HandleStrokeFinished;
            }
        }

        private void OnDisable()
        {
            if (spawner != null)
            {
                spawner.Collected -= HandleIngredientCollected;
            }

            if (strokeInput != null)
            {
                strokeInput.StrokeFinished -= HandleStrokeFinished;
            }
        }

        public void ClearWorkbench()
        {
            if (_workbench.Count == 0)
            {
                return;
            }

            _workbench.Clear();
            WorkbenchChanged?.Invoke();
        }

        private void HandleIngredientCollected(IngredientData ingredient)
        {
            if (ingredient == null)
            {
                return;
            }

            _workbench.Add(ingredient);
            WorkbenchChanged?.Invoke();
        }

        private void HandleStrokeFinished(IReadOnlyList<Vector2> stroke)
        {
            if (!_session.IsConfigured)
            {
                return;
            }

            CraftOutcome outcome = _session.SubmitStroke(stroke, _workbench);
            CraftResolved?.Invoke(outcome);

            // Нераспознанный штрих не тратит собранное: игрок просто
            // начертил неразборчиво и может повторить.
            if (outcome != CraftOutcome.RuneNotRecognized)
            {
                ClearWorkbench();
            }
        }
    }
}
