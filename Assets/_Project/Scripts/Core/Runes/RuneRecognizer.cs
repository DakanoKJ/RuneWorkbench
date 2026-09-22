using System;
using System.Collections.Generic;
using RuneWorkbench.Core.Data;
using UnityEngine;

namespace RuneWorkbench.Core.Runes
{
    /// <summary>
    /// Сравнивает начерченное с библиотекой эталонных рун и сообщает результат.
    /// О заказах и ингредиентах не знает ничего: его дело — ответить, какая
    /// это руна и насколько уверенно. Решение, годится ли она текущему заказу,
    /// принимает CraftingValidator, подписанный на событие StrokeEvaluated.
    ///
    /// Эталоны нормализуются один раз при создании, дальше каждая попытка
    /// стоит только нормализации самого штриха и прохода по библиотеке.
    /// </summary>
    public sealed class RuneRecognizer
    {
        private readonly List<RuneData> _runes = new List<RuneData>();
        private readonly List<Vector2[]> _templates = new List<Vector2[]>();

        /// <summary>Срабатывает на каждую попытку — и удачную, и провальную.</summary>
        public event Action<RuneRecognitionResult> StrokeEvaluated;

        public int TemplateCount
        {
            get { return _templates.Count; }
        }

        public RuneRecognizer(IReadOnlyList<RuneData> runes)
        {
            if (runes == null)
            {
                throw new ArgumentNullException("runes");
            }

            for (int i = 0; i < runes.Count; i++)
            {
                RuneData rune = runes[i];
                if (rune == null)
                {
                    continue;
                }

                Vector2[] template = DollarOne.Normalize(rune.strokePoints, rune.rotationInvariant);
                if (template == null)
                {
                    Debug.LogWarningFormat("Руна {0} пропущена: эталон пустой или вырожденный", rune.name);
                    continue;
                }

                _runes.Add(rune);
                _templates.Add(template);
            }
        }

        /// <summary>
        /// Единственная точка входа: сюда приходит траектория пальца,
        /// спроецированная на плоскость стола.
        /// </summary>
        public RuneRecognitionResult Recognize(IReadOnlyList<Vector2> stroke)
        {
            if (_templates.Count == 0)
            {
                return Publish(RuneRecognitionResult.None);
            }

            RuneData bestRune = null;
            float bestScore = 0f;
            bool bestPassedThreshold = false;

            // Нормализация зависит только от режима поворота, так что штрих
            // раскладывается максимум двумя способами, а не по разу на руну.
            Vector2[] alignedStroke = DollarOne.Normalize(stroke, true);
            Vector2[] rawStroke = DollarOne.Normalize(stroke, false);
            if (alignedStroke == null || rawStroke == null)
            {
                return Publish(RuneRecognitionResult.None);
            }

            for (int i = 0; i < _templates.Count; i++)
            {
                RuneData rune = _runes[i];
                Vector2[] candidate = rune.rotationInvariant ? alignedStroke : rawStroke;

                float score = DollarOne.Score(candidate, _templates[i], rune.rotationInvariant);
                if (score <= bestScore)
                {
                    continue;
                }

                bestScore = score;
                bestRune = rune;
                bestPassedThreshold = score >= rune.recognitionThreshold;
            }

            return Publish(new RuneRecognitionResult(bestRune, bestScore, bestPassedThreshold));
        }

        private RuneRecognitionResult Publish(RuneRecognitionResult result)
        {
            StrokeEvaluated?.Invoke(result);
            return result;
        }
    }
}
