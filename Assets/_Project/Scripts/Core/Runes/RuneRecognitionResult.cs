using RuneWorkbench.Core.Data;

namespace RuneWorkbench.Core.Runes
{
    /// <summary>
    /// Чем закончилась попытка распознать начерченное: ближайшая руна, её
    /// оценка схожести и прошла ли эта оценка порог самой руны.
    /// Ближайшая руна возвращается и при провале — это нужно для
    /// исследовательской части, чтобы видеть, с кем именно путается жест.
    /// </summary>
    public readonly struct RuneRecognitionResult
    {
        public readonly RuneData Rune;
        public readonly float Score;
        public readonly bool IsRecognized;

        public RuneRecognitionResult(RuneData rune, float score, bool isRecognized)
        {
            Rune = rune;
            Score = score;
            IsRecognized = isRecognized;
        }

        /// <summary>Распознавать было нечего или библиотека рун пуста.</summary>
        public static RuneRecognitionResult None
        {
            get { return new RuneRecognitionResult(null, 0f, false); }
        }
    }
}
