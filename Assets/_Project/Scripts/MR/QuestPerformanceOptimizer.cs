using UnityEngine;

namespace RuneWorkbench.MR
{
    /// <summary>
    /// Автоматическая оптимизация производительности на Meta Quest 3:
    /// включает Dynamic Fixed Foveated Rendering (HighTop), запрашивает 90 Гц
    /// и оптимальный профиль CPU/GPU, отключает лишний VSync.
    /// </summary>
    public sealed class QuestPerformanceOptimizer : MonoBehaviour
    {
        [Tooltip("Целевая частота обновления дисплея Quest, Гц")]
        [SerializeField] private float targetRefreshRate = 90f;

        private void Start()
        {
            if (Application.isEditor)
            {
                return;
            }

            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = Mathf.RoundToInt(targetRefreshRate);

            // Dynamic Fixed Foveated Rendering существенно разгружает GPU Quest 3
            // без заметной потери чёткости в центре поля зрения.
            OVRManager.fixedFoveatedRenderingLevel = OVRManager.FixedFoveatedRenderingLevel.HighTop;
            OVRManager.useDynamicFixedFoveatedRendering = true;

            OVRPlugin.suggestedCpuPerfLevel = OVRPlugin.ProcessorPerformanceLevel.SustainedHigh;
            OVRPlugin.suggestedGpuPerfLevel = OVRPlugin.ProcessorPerformanceLevel.SustainedHigh;

            float[] freqs = OVRPlugin.systemDisplayFrequenciesAvailable;
            if (freqs != null && freqs.Length > 0)
            {
                float best = freqs[0];
                float bestDiff = Mathf.Abs(best - targetRefreshRate);
                for (int i = 1; i < freqs.Length; i++)
                {
                    float diff = Mathf.Abs(freqs[i] - targetRefreshRate);
                    if (diff < bestDiff)
                    {
                        best = freqs[i];
                        bestDiff = diff;
                    }
                }

                OVRPlugin.systemDisplayFrequency = best;
            }
        }
    }
}
