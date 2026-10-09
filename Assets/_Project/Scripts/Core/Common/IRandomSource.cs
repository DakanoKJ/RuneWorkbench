namespace RuneWorkbench.Core.Common
{
    /// <summary>
    /// Источник случайности. Вынесен за интерфейс, чтобы тесты подставляли
    /// предсказуемую последовательность вместо UnityEngine.Random.
    /// </summary>
    public interface IRandomSource
    {
        int Range(int minInclusive, int maxExclusive);
    }
}
