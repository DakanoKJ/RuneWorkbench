using System.Collections.Generic;
using RuneWorkbench.Core;
using RuneWorkbench.Core.Crafting;
using RuneWorkbench.Core.Data;
using RuneWorkbench.Core.Orders;
using RuneWorkbench.Core.Runes;
using UnityEngine;

namespace RuneWorkbench.Debugging
{
    /// <summary>
    /// Плоский стенд игрового цикла: заказ, верстак и черчение руны мышью —
    /// всё в Editor, без шлема и без Meta SDK. Нужен, чтобы отлаживать логику
    /// и подбирать пороги распознавания, не тратя по несколько минут на
    /// пересборку и надевание Quest на каждую правку.
    ///
    /// Весь ввод сделан на IMGUI-событиях, поэтому стенд одинаково работает
    /// при любом активном бэкенде ввода в настройках проекта.
    /// </summary>
    [RequireComponent(typeof(GameSession))]
    public sealed class WorkbenchDebugHud : MonoBehaviour
    {
        private const float MinPointDistance = 4f;
        private const int MaxLogLines = 12;

        [SerializeField] private List<IngredientData> palette = new List<IngredientData>();

        private readonly List<Vector2> _stroke = new List<Vector2>();
        private readonly List<IngredientData> _workbench = new List<IngredientData>();
        private readonly List<string> _log = new List<string>();

        private GameSession _session;
        private Rect _canvasRect;
        private bool _isDrawing;
        private string _lastRecognition = "—";

        private void Awake()
        {
            _session = GetComponent<GameSession>();
        }

        private void Start()
        {
            if (!_session.IsConfigured)
            {
                return;
            }

            _session.Orders.OrderStarted += HandleOrderStarted;
            _session.Orders.OrderCompleted += HandleOrderCompleted;
            _session.Orders.OrderFailed += HandleOrderFailed;
            _session.Score.GameOver += HandleGameOver;
            _session.Score.FinalCraftUnlocked += HandleFinalCraftUnlocked;
            _session.Recognizer.StrokeEvaluated += HandleStrokeEvaluated;
        }

        private void OnDestroy()
        {
            if (_session == null || !_session.IsConfigured)
            {
                return;
            }

            _session.Orders.OrderStarted -= HandleOrderStarted;
            _session.Orders.OrderCompleted -= HandleOrderCompleted;
            _session.Orders.OrderFailed -= HandleOrderFailed;
            _session.Score.GameOver -= HandleGameOver;
            _session.Score.FinalCraftUnlocked -= HandleFinalCraftUnlocked;
            _session.Recognizer.StrokeEvaluated -= HandleStrokeEvaluated;
        }

        private void OnGUI()
        {
            if (!_session.IsConfigured)
            {
                GUI.Label(new Rect(20f, 20f, 600f, 40f),
                    "GameSession не настроена — соберите стенд через меню Rune Workbench");
                return;
            }

            GUILayout.BeginArea(new Rect(10f, 10f, 320f, Screen.height - 20f), GUI.skin.box);
            DrawOrderPanel();
            GUILayout.Space(10f);
            DrawLogPanel();
            GUILayout.EndArea();

            GUILayout.BeginArea(new Rect(Screen.width - 290f, 10f, 280f, Screen.height - 20f), GUI.skin.box);
            DrawWorkbenchPanel();
            GUILayout.EndArea();

            DrawRuneCanvas();
        }

        private void DrawOrderPanel()
        {
            GUILayout.Label("ЗАКАЗ", GUI.skin.box);

            ActiveOrder order = _session.Orders.Current;
            if (order == null)
            {
                GUILayout.Label(_session.Orders.IsRunning ? "Пауза между заказами…" : "Заказов нет");
            }
            else
            {
                GUILayout.Label(order.Recipe.displayName);
                GUILayout.Label(string.Format("Время: {0:F1} с", order.TimeRemaining));

                Rect bar = GUILayoutUtility.GetRect(280f, 12f);
                EditorLikeBar(bar, order.NormalizedTimeRemaining);

                GUILayout.Label("Нужно собрать:");
                for (int i = 0; i < order.Recipe.ingredients.Count; i++)
                {
                    IngredientRequirement requirement = order.Recipe.ingredients[i];
                    if (requirement.ingredient == null)
                    {
                        continue;
                    }

                    GUILayout.Label(string.Format("  {0} × {1}  (на верстаке: {2})",
                        requirement.ingredient.displayName,
                        requirement.count,
                        CountOnWorkbench(requirement.ingredient)));
                }

                GUILayout.Label("Руна: " + (order.Recipe.requiredRune != null
                    ? order.Recipe.requiredRune.displayName
                    : "не задана"));
            }

            GUILayout.Space(8f);
            GUILayout.Label(string.Format("Монеты: {0}    Репутация: {1}", _session.Score.Currency, _session.Score.Reputation));
            GUILayout.Label("Тир сложности: " + _session.Orders.CurrentTier);
            GUILayout.Label("Распознано: " + _lastRecognition);
        }

        private void DrawWorkbenchPanel()
        {
            GUILayout.Label("ВЕРСТАК", GUI.skin.box);

            if (_workbench.Count == 0)
            {
                GUILayout.Label("пусто");
            }
            else
            {
                for (int i = _workbench.Count - 1; i >= 0; i--)
                {
                    GUILayout.BeginHorizontal();
                    GUILayout.Label(_workbench[i].displayName);
                    if (GUILayout.Button("убрать", GUILayout.Width(70f)))
                    {
                        _workbench.RemoveAt(i);
                    }

                    GUILayout.EndHorizontal();
                }

                if (GUILayout.Button("Очистить верстак"))
                {
                    _workbench.Clear();
                }
            }

            GUILayout.Space(12f);
            GUILayout.Label("ПОЛОЖИТЬ НА ВЕРСТАК", GUI.skin.box);
            for (int i = 0; i < palette.Count; i++)
            {
                IngredientData ingredient = palette[i];
                if (ingredient == null)
                {
                    continue;
                }

                if (GUILayout.Button(ingredient.displayName))
                {
                    _workbench.Add(ingredient);
                }
            }
        }

        private void DrawLogPanel()
        {
            GUILayout.Label("СОБЫТИЯ", GUI.skin.box);
            for (int i = _log.Count - 1; i >= 0; i--)
            {
                GUILayout.Label(_log[i]);
            }
        }

        /// <summary>Холст в центре экрана: здесь мышь заменяет палец на столешнице.</summary>
        private void DrawRuneCanvas()
        {
            float width = Mathf.Min(420f, Screen.width - 640f);
            float height = Mathf.Min(420f, Screen.height - 120f);
            _canvasRect = new Rect((Screen.width - width) * 0.5f, 60f, width, height);

            GUI.Box(_canvasRect, "Чертите руну мышью");
            HandleStrokeInput();
            DrawStroke();

            Rect buttons = new Rect(_canvasRect.x, _canvasRect.yMax + 8f, _canvasRect.width, 30f);
            GUILayout.BeginArea(buttons);
            GUILayout.BeginHorizontal();

            if (GUILayout.Button("Стереть"))
            {
                _stroke.Clear();
            }

            GUI.enabled = _stroke.Count > 1;
            if (GUILayout.Button("Отправить крафт"))
            {
                SubmitCraft();
            }

            GUI.enabled = true;
            GUILayout.EndHorizontal();
            GUILayout.EndArea();
        }

        private void HandleStrokeInput()
        {
            Event current = Event.current;
            bool inside = _canvasRect.Contains(current.mousePosition);

            if (current.type == EventType.MouseDown && current.button == 0 && inside)
            {
                _stroke.Clear();
                _isDrawing = true;
                AddPoint(current.mousePosition);
                current.Use();
            }
            else if (current.type == EventType.MouseDrag && _isDrawing)
            {
                AddPoint(current.mousePosition);
                current.Use();
            }
            else if (current.type == EventType.MouseUp && _isDrawing)
            {
                _isDrawing = false;
                current.Use();
            }
        }

        /// <summary>
        /// Переводит экранную точку в координаты холста с осью Y вверх — так же,
        /// как слой MR будет проецировать палец на плоскость стола.
        /// </summary>
        private void AddPoint(Vector2 mousePosition)
        {
            Vector2 point = new Vector2(
                mousePosition.x - _canvasRect.xMin,
                _canvasRect.yMax - mousePosition.y);

            if (_stroke.Count > 0 && Vector2.Distance(_stroke[_stroke.Count - 1], point) < MinPointDistance)
            {
                return;
            }

            _stroke.Add(point);
        }

        private void DrawStroke()
        {
            if (_stroke.Count < 2 || Event.current.type != EventType.Repaint)
            {
                return;
            }

            for (int i = 1; i < _stroke.Count; i++)
            {
                Vector2 from = ToScreen(_stroke[i - 1]);
                Vector2 to = ToScreen(_stroke[i]);
                DrawSegment(from, to);
            }
        }

        private Vector2 ToScreen(Vector2 point)
        {
            return new Vector2(_canvasRect.xMin + point.x, _canvasRect.yMax - point.y);
        }

        /// <summary>Отрезок рисуется повёрнутым прямоугольником — в IMGUI линий нет.</summary>
        private static void DrawSegment(Vector2 from, Vector2 to)
        {
            Matrix4x4 saved = GUI.matrix;
            Color savedColor = GUI.color;

            float length = Vector2.Distance(from, to);
            float angle = Mathf.Atan2(to.y - from.y, to.x - from.x) * Mathf.Rad2Deg;

            GUIUtility.RotateAroundPivot(angle, from);
            GUI.color = new Color(0.45f, 0.85f, 1f);
            GUI.DrawTexture(new Rect(from.x, from.y - 1.5f, length, 3f), Texture2D.whiteTexture);

            GUI.color = savedColor;
            GUI.matrix = saved;
        }

        private static void EditorLikeBar(Rect rect, float fill)
        {
            Color saved = GUI.color;

            GUI.color = new Color(0.2f, 0.2f, 0.2f);
            GUI.DrawTexture(rect, Texture2D.whiteTexture);

            GUI.color = fill > 0.3f ? new Color(0.4f, 0.8f, 0.4f) : new Color(0.9f, 0.4f, 0.3f);
            GUI.DrawTexture(new Rect(rect.x, rect.y, rect.width * fill, rect.height), Texture2D.whiteTexture);

            GUI.color = saved;
        }

        private void SubmitCraft()
        {
            CraftOutcome outcome = _session.SubmitStroke(_stroke, _workbench);
            AddLog("Крафт: " + Describe(outcome));

            if (outcome != CraftOutcome.RuneNotRecognized)
            {
                _workbench.Clear();
            }

            _stroke.Clear();
        }

        private int CountOnWorkbench(IngredientData ingredient)
        {
            int count = 0;
            for (int i = 0; i < _workbench.Count; i++)
            {
                if (_workbench[i] == ingredient)
                {
                    count++;
                }
            }

            return count;
        }

        private static string Describe(CraftOutcome outcome)
        {
            switch (outcome)
            {
                case CraftOutcome.Success: return "успех";
                case CraftOutcome.WrongRune: return "не та руна";
                case CraftOutcome.WrongIngredients: return "не тот набор";
                case CraftOutcome.NoActiveOrder: return "нет активного заказа";
                case CraftOutcome.RuneNotRecognized: return "руна не распознана";
                default: return outcome.ToString();
            }
        }

        private void HandleOrderStarted(ActiveOrder order)
        {
            AddLog("Новый заказ: " + order.Recipe.displayName);
        }

        private void HandleOrderCompleted(RecipeData recipe)
        {
            AddLog("Заказ выполнен: " + recipe.displayName);
        }

        private void HandleOrderFailed(RecipeData recipe, OrderFailReason reason)
        {
            AddLog(string.Format("Провал ({0}): {1}",
                reason == OrderFailReason.Timeout ? "время вышло" : "ошибка крафта",
                recipe.displayName));
        }

        private void HandleGameOver()
        {
            AddLog("GAME OVER — репутация кончилась");
        }

        private void HandleFinalCraftUnlocked()
        {
            AddLog("Открыт финальный крафт");
        }

        private void HandleStrokeEvaluated(RuneRecognitionResult result)
        {
            _lastRecognition = result.Rune == null
                ? "ничего"
                : string.Format("{0} ({1:F2}{2})", result.Rune.displayName, result.Score, result.IsRecognized ? "" : ", ниже порога");
        }

        private void AddLog(string line)
        {
            _log.Add(line);
            if (_log.Count > MaxLogLines)
            {
                _log.RemoveAt(0);
            }
        }
    }
}
