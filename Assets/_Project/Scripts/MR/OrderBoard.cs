using System.Collections.Generic;
using System.Text;
using RuneWorkbench.Core;
using RuneWorkbench.Core.Crafting;
using RuneWorkbench.Core.Data;
using RuneWorkbench.Core.Orders;
using TMPro;
using UnityEngine;

namespace RuneWorkbench.MR
{
    /// <summary>
    /// Табличка над дальним краем верстака: текущий заказ, таймер, что уже
    /// собрано, какую руну чертить, монеты и репутация, отклик на крафт.
    ///
    /// Только показывает: слушает события сессии и моста, в логику не
    /// вмешивается. Единственное действие — кнопка «Заново» после конца
    /// партии.
    /// </summary>
    public sealed class OrderBoard : MonoBehaviour
    {
        [SerializeField] private GameSession session;
        [SerializeField] private MrGameBridge bridge;
        [SerializeField] private WorkbenchArea area;
        [SerializeField] private DeliveryPortal portal;

        [Header("Содержимое таблички")]
        [Tooltip("Всё, что двигается вместе с табличкой")]
        [SerializeField] private Transform board;
        [SerializeField] private TMP_Text title;
        [SerializeField] private TMP_Text details;
        [SerializeField] private TMP_Text status;
        [SerializeField] private TMP_Text feedback;
        [SerializeField] private LineRenderer timerBar;
        [SerializeField] private LineRenderer runePreview;

        [Tooltip("Появляется у ближнего края стола, когда партия окончена")]
        [SerializeField] private FingerButton restartButton;

        [Header("Размещение")]
        [Tooltip("Высота низа таблички над столом, метры")]
        [SerializeField] private float heightAboveTable = 0.12f;

        [Tooltip("Наклон назад, градусы: игрок смотрит на табличку сверху")]
        [SerializeField] private float tilt = 20f;

        [SerializeField] private float timerBarWidth = 0.42f;
        [SerializeField] private float runePreviewSize = 0.09f;
        [SerializeField] private float feedbackDuration = 2.5f;

        private static readonly Color Good = new Color(0.45f, 0.9f, 0.5f);
        private static readonly Color Bad = new Color(1f, 0.4f, 0.35f);
        private static readonly Color Warning = new Color(1f, 0.8f, 0.35f);

        private readonly StringBuilder _text = new StringBuilder();
        private readonly Dictionary<IngredientData, int> _onWorkbench = new Dictionary<IngredientData, int>();

        private RuneData _shownRune;
        private int _shownSeconds = -1;
        private float _feedbackUntil;
        private bool _subscribed;

        private void Start()
        {
            if (session == null || !session.IsConfigured)
            {
                enabled = false;
                return;
            }

            session.Orders.OrderStarted += HandleOrderStarted;
            session.Orders.OrderCompleted += HandleOrderCompleted;
            session.Orders.OrderFailed += HandleOrderFailed;
            session.Score.CurrencyChanged += HandleScoreChanged;
            session.Score.ReputationChanged += HandleScoreChanged;
            session.Score.GameOver += HandleGameOver;
            session.Score.FinalCraftUnlocked += HandleFinalCraftUnlocked;
            session.Restarted += HandleRestarted;

            if (bridge != null)
            {
                bridge.WorkbenchChanged += Refresh;
                bridge.CraftResolved += HandleCraftResolved;
                bridge.PurchaseRejected += HandlePurchaseRejected;
                bridge.EmergencyAdvanceGranted += HandleEmergencyAdvanceGranted;
            }

            if (area != null)
            {
                area.Defined += HandleAreaDefined;
                area.Cleared += HandleAreaCleared;
            }

            if (portal != null)
            {
                portal.ArtifactDelivered += HandleArtifactDelivered;
            }

            if (restartButton != null)
            {
                restartButton.Pressed += HandleRestartPressed;
            }

            _subscribed = true;
            SetVisible(area != null && area.IsDefined);
            Refresh();
        }

        private void OnDestroy()
        {
            if (!_subscribed)
            {
                return;
            }

            session.Orders.OrderStarted -= HandleOrderStarted;
            session.Orders.OrderCompleted -= HandleOrderCompleted;
            session.Orders.OrderFailed -= HandleOrderFailed;
            session.Score.CurrencyChanged -= HandleScoreChanged;
            session.Score.ReputationChanged -= HandleScoreChanged;
            session.Score.GameOver -= HandleGameOver;
            session.Score.FinalCraftUnlocked -= HandleFinalCraftUnlocked;
            session.Restarted -= HandleRestarted;

            if (bridge != null)
            {
                bridge.WorkbenchChanged -= Refresh;
                bridge.CraftResolved -= HandleCraftResolved;
                bridge.PurchaseRejected -= HandlePurchaseRejected;
                bridge.EmergencyAdvanceGranted -= HandleEmergencyAdvanceGranted;
            }

            if (portal != null)
            {
                portal.ArtifactDelivered -= HandleArtifactDelivered;
            }

            if (area != null)
            {
                area.Defined -= HandleAreaDefined;
                area.Cleared -= HandleAreaCleared;
            }

            if (restartButton != null)
            {
                restartButton.Pressed -= HandleRestartPressed;
            }
        }

        private void Update()
        {
            UpdateTimer();

            if (feedback != null && feedback.gameObject.activeSelf && Time.time >= _feedbackUntil)
            {
                feedback.gameObject.SetActive(false);
            }
        }

        // ---------- Размещение ----------

        private void HandleAreaDefined()
        {
            Transform zone = area.transform;

            // Над дальним краем, лицом к игроку и с наклоном назад —
            // как пюпитр: снизу видна вся зона, сверху читается заказ.
            Vector3 farEdge = zone.TransformPoint(new Vector3(0f, heightAboveTable, area.Size.y * 0.5f));
            board.SetPositionAndRotation(farEdge, zone.rotation * Quaternion.Euler(tilt, 0f, 0f));

            // «Заново» — над серединой ближнего края: после конца партии
            // руны не чертят, и кнопка никому не мешает.
            if (restartButton != null)
            {
                Vector3 local = new Vector3(0f, 0.12f, -area.Size.y * 0.5f);
                restartButton.transform.SetPositionAndRotation(zone.TransformPoint(local), zone.rotation);
            }

            SetVisible(true);
            Refresh();
        }

        private void HandleAreaCleared()
        {
            SetVisible(false);
        }

        private void SetVisible(bool visible)
        {
            if (board != null)
            {
                board.gameObject.SetActive(visible);
            }

            UpdateRestartButton();
        }

        private void UpdateRestartButton()
        {
            if (restartButton == null)
            {
                return;
            }

            bool boardShown = board != null && board.gameObject.activeSelf;
            restartButton.gameObject.SetActive(boardShown && session.Score.IsGameOver);
        }

        // ---------- События игры ----------

        private void HandleOrderStarted(ActiveOrder order)
        {
            Refresh();
        }

        private void HandleOrderCompleted(RecipeData recipe)
        {
            ShowFeedback("Скрафчено! Отправьте в портал слева", Good);
            Refresh();
        }

        private void HandleArtifactDelivered(RecipeData recipe, int bonus)
        {
            string recipeName = recipe != null ? recipe.displayName : "Артефакт";
            ShowFeedback(recipeName + " сдан в портал! +" + bonus, Good);
            Refresh();
        }

        private void HandleOrderFailed(RecipeData recipe, OrderFailReason reason)
        {
            // Провал крафта подробнее объясняет CraftResolved — он приходит
            // следом и перепишет сообщение.
            ShowFeedback(reason == OrderFailReason.Timeout ? "Время вышло" : "Заказ провален", Bad);
            Refresh();
        }

        private void HandleCraftResolved(CraftOutcome outcome)
        {
            switch (outcome)
            {
                case CraftOutcome.WrongRune:
                    ShowFeedback("Не та руна", Bad);
                    area?.FlashError();
                    break;
                case CraftOutcome.WrongIngredients:
                    ShowFeedback("Не те ингредиенты", Bad);
                    area?.FlashError();
                    break;
                case CraftOutcome.RuneNotRecognized:
                    ShowFeedback("Руна не распознана — начертите ещё раз", Warning);
                    area?.FlashError(0.45f);
                    break;
                case CraftOutcome.NoActiveOrder:
                    ShowFeedback("Сейчас нет заказа", Warning);
                    break;
            }
        }

        private void HandleScoreChanged(int value)
        {
            Refresh();
        }

        private void HandleGameOver()
        {
            ShowFeedback("Репутация исчерпана", Bad);
            Refresh();
            UpdateRestartButton();
        }

        private void HandleRestarted()
        {
            ShowFeedback("Новая партия", Good);
            Refresh();
            UpdateRestartButton();
        }

        private void HandlePurchaseRejected(IngredientData ingredient)
        {
            ShowFeedback(session.Score.IsGameOver ? "Партия окончена" : "Не хватает монет", Warning);
        }

        private void HandleEmergencyAdvanceGranted(int amount)
        {
            ShowFeedback("Аванс гильдии: +" + amount + " мон.", Warning);
        }

        private void HandleFinalCraftUnlocked()
        {
            ShowFeedback("Открыт финальный крафт!", Good);
        }

        private void HandleRestartPressed()
        {
            if (session.Score.IsGameOver)
            {
                session.Restart();
            }
        }

        // ---------- Отрисовка ----------

        private void ShowFeedback(string message, Color color)
        {
            if (feedback == null)
            {
                return;
            }

            feedback.text = message;
            feedback.color = color;
            feedback.gameObject.SetActive(true);
            _feedbackUntil = Time.time + feedbackDuration;
        }

        /// <summary>Перестраивает текст таблички — только по событиям, не каждый кадр.</summary>
        private void Refresh()
        {
            if (!_subscribed)
            {
                return;
            }

            ActiveOrder order = session.Orders.Current;
            CountWorkbench();

            if (title != null)
            {
                title.text = TitleFor(order);
            }

            if (details != null)
            {
                if (session.Score.IsGameOver)
                {
                    details.text = "Выполнено заказов: " + session.Orders.CompletedOrders +
                                   "\n\nЧтобы сыграть ещё, задержите палец на кнопке «Заново» у края стола";
                }
                else
                {
                    details.text = order != null ? DetailsFor(order.Recipe) : WorkbenchLine();
                }
            }

            if (status != null)
            {
                status.text = string.Format("Монеты: {0}    Репутация: {1}",
                    session.Score.Currency, session.Score.Reputation);
            }

            ShowRune(order != null ? order.Recipe.requiredRune : null);
            UpdateTableMatReaction(order);
            GameSettingsStore.RecordProgress(session.Score.Currency, session.Orders.CompletedOrders);
            _shownSeconds = -1;
            UpdateTimer();
        }

        private void UpdateTableMatReaction(ActiveOrder order)
        {
            if (area == null)
            {
                return;
            }

            if (order != null && order.Recipe != null && AreAllIngredientsReady(order.Recipe))
            {
                // Все ингредиенты собраны — рунический круг переливается изумрудно-золотым («Можно чертить!»)
                area.SetMatState(new Color(0.20f, 0.96f, 0.56f, 1f), new Color(0.76f, 1.0f, 0.72f, 1f), 1.9f);
            }
            else
            {
                area.SetMatState(new Color(1.0f, 0.68f, 0.20f, 1f), new Color(1.0f, 0.88f, 0.48f, 1f), 1.0f);
            }
        }

        private bool AreAllIngredientsReady(RecipeData recipe)
        {
            if (recipe == null || recipe.ingredients == null || recipe.ingredients.Count == 0)
            {
                return false;
            }

            int totalRequired = 0;
            for (int i = 0; i < recipe.ingredients.Count; i++)
            {
                IngredientRequirement req = recipe.ingredients[i];
                if (req.ingredient == null) continue;
                totalRequired += req.count;
                _onWorkbench.TryGetValue(req.ingredient, out int have);
                if (have != req.count)
                {
                    return false;
                }
            }

            return bridge != null && bridge.Workbench.Count == totalRequired;
        }

        private string TitleFor(ActiveOrder order)
        {
            if (session.Score.IsGameOver)
            {
                return "Игра окончена";
            }

            if (order == null)
            {
                return session.Orders.IsRunning ? "Ждём следующий заказ…" : "Заказов нет";
            }

            return order.Recipe.displayName;
        }

        private string DetailsFor(RecipeData recipe)
        {
            _text.Length = 0;
            _text.Append("Нужно:\n");

            for (int i = 0; i < recipe.ingredients.Count; i++)
            {
                IngredientRequirement requirement = recipe.ingredients[i];
                if (requirement.ingredient == null)
                {
                    continue;
                }

                int have;
                _onWorkbench.TryGetValue(requirement.ingredient, out have);

                // Собранное с запасом подсвечено тёмно-зелёным (контрастно на пергаменте), недостающее — обычным.
                bool enough = have >= requirement.count;
                _text.Append(enough ? "<color=#1B6E2D>" : "")
                    .Append("• ").Append(requirement.ingredient.displayName)
                    .Append("  ").Append(have).Append('/').Append(requirement.count)
                    .Append(enough ? "</color>" : "")
                    .Append('\n');
            }

            _text.Append("\nРуна: ")
                .Append(recipe.requiredRune != null ? recipe.requiredRune.displayName : "—")
                .Append('\n')
                .Append(WorkbenchLine());

            return _text.ToString();
        }

        /// <summary>
        /// Лишнее на верстаке проваливает крафт, поэтому игрок должен видеть
        /// не только нужное, но и всё, что уже набрал.
        /// </summary>
        private string WorkbenchLine()
        {
            if (bridge == null || bridge.Workbench.Count == 0)
            {
                return "На верстаке пусто";
            }

            StringBuilder line = new StringBuilder("На верстаке: ");
            bool first = true;
            foreach (KeyValuePair<IngredientData, int> entry in _onWorkbench)
            {
                if (!first)
                {
                    line.Append(", ");
                }

                line.Append(entry.Key.displayName);
                if (entry.Value > 1)
                {
                    line.Append(" ×").Append(entry.Value);
                }

                first = false;
            }

            return line.ToString();
        }

        private void CountWorkbench()
        {
            _onWorkbench.Clear();
            if (bridge == null)
            {
                return;
            }

            IReadOnlyList<IngredientData> items = bridge.Workbench;
            for (int i = 0; i < items.Count; i++)
            {
                int count;
                _onWorkbench.TryGetValue(items[i], out count);
                _onWorkbench[items[i]] = count + 1;
            }
        }

        private bool _wasPaused;
        private Material _timerBarMaterial;
        private static readonly Color PausedBarColor = new Color(0.78f, 0.56f, 0.18f);

        /// <summary>
        /// Полоска таймера и секунды. Текст меняется раз в секунду или при паузе,
        /// полоска — каждый кадр, цвет уходит от зелёного к красному (на паузе — янтарный).
        /// </summary>
        private void UpdateTimer()
        {
            ActiveOrder order = _subscribed ? session.Orders.Current : null;
            bool paused = session != null && session.IsPaused;

            if (timerBar != null)
            {
                timerBar.enabled = order != null;
                if (order != null)
                {
                    float fill = Mathf.Clamp01(order.NormalizedTimeRemaining);
                    float left = -timerBarWidth * 0.5f;
                    timerBar.SetPosition(0, new Vector3(left, 0f, 0f));
                    timerBar.SetPosition(1, new Vector3(left + timerBarWidth * fill, 0f, 0f));

                    if (_timerBarMaterial == null)
                    {
                        _timerBarMaterial = timerBar.material;
                    }
                    _timerBarMaterial.color = paused ? PausedBarColor : Color.Lerp(Bad, Good, fill);
                }
            }

            if (order == null || title == null)
            {
                _wasPaused = paused;
                return;
            }

            int seconds = Mathf.CeilToInt(order.TimeRemaining);
            if (seconds != _shownSeconds || paused != _wasPaused)
            {
                _shownSeconds = seconds;
                _wasPaused = paused;
                title.text = paused
                    ? "<color=#A64B00>[ПАУЗА]</color> " + order.Recipe.displayName + "  " + seconds + " с"
                    : order.Recipe.displayName + "   " + seconds + " с";
            }
        }

        /// <summary>
        /// Эталонный штрих руны, вписанный в квадрат: по одному названию
        /// игрок не знает, что чертить.
        /// </summary>
        private void ShowRune(RuneData rune)
        {
            if (runePreview == null || rune == _shownRune)
            {
                return;
            }

            _shownRune = rune;

            if (rune == null || rune.strokePoints.Count < 2)
            {
                runePreview.positionCount = 0;
                return;
            }

            Vector2 min = rune.strokePoints[0];
            Vector2 max = min;
            for (int i = 1; i < rune.strokePoints.Count; i++)
            {
                min = Vector2.Min(min, rune.strokePoints[i]);
                max = Vector2.Max(max, rune.strokePoints[i]);
            }

            Vector2 center = (min + max) * 0.5f;
            float extent = Mathf.Max(max.x - min.x, max.y - min.y);
            float scale = extent > 0f ? runePreviewSize / extent : 0f;

            runePreview.positionCount = rune.strokePoints.Count;
            for (int i = 0; i < rune.strokePoints.Count; i++)
            {
                Vector2 point = (rune.strokePoints[i] - center) * scale;
                runePreview.SetPosition(i, new Vector3(point.x, point.y, 0f));
            }
        }
    }
}
