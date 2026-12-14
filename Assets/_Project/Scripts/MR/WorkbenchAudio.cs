using System;
using UnityEngine;

namespace RuneWorkbench.MR
{
    /// <summary>
    /// Пространственное аудио для верстака: звон монет, искры рун, триумф крафта
    /// и шипение ошибок.
    ///
    /// Поддерживает назначение внешних AudioClip через инспектор, а при их
    /// отсутствии — процедурно синтезирует звуковые волны в памяти (AudioClip.Create)
    /// при старте. Это делает звук полностью автономным и работающим «из коробки»
    /// без внешних ассетов.
    /// </summary>
    public sealed class WorkbenchAudio : MonoBehaviour
    {
        private const int SampleRate = 44100;

        [Header("Переопределение звуков (опционально)")]
        [SerializeField] private AudioClip successClip;
        [SerializeField] private AudioClip failureClip;
        [SerializeField] private AudioClip coinClip;
        [SerializeField] private AudioClip strokeTickClip;
        [SerializeField] private AudioClip purchaseClip;

        [Header("Фоновая музыка (CC0)")]
        [SerializeField] private AudioClip musicClip;
        [Range(0f, 1f)] [SerializeField] private float musicVolume = 0.22f;
        [SerializeField] private bool playMusicOnStart = true;

        [Header("Громкость")]
        [Range(0f, 1f)] [SerializeField] private float masterVolume = 0.85f;
        [Range(0f, 1f)] [SerializeField] private float strokeVolume = 0.4f;

        private AudioSource _audioSource;
        private AudioSource _coinSource;
        private AudioSource _musicSource;
        private float _lastStrokeSoundTime;

        /// <summary>Выключен ли весь звук и музыка на верстаке.</summary>
        public bool IsMuted { get; private set; }

        /// <summary>Текущая громкость эффектов (0..1).</summary>
        public float SfxVolume => masterVolume;

        /// <summary>Текущая громкость фоновой музыки (0..1).</summary>
        public float MusicVolume => musicVolume;

        /// <summary>Переключает режим без звука для эффектов и фоновой музыки.</summary>
        public void ToggleMute()
        {
            SetMuted(!IsMuted);
        }

        public void SetMuted(bool muted)
        {
            IsMuted = muted;
            GameSettingsStore.IsMuted = muted;
            ApplyAudioSettings();
        }

        public void SetSfxVolume(float volume)
        {
            masterVolume = Mathf.Clamp01(volume);
            GameSettingsStore.SfxVolume = masterVolume;
            ApplyAudioSettings();
        }

        public void SetMusicVolume(float volume)
        {
            musicVolume = Mathf.Clamp01(volume);
            GameSettingsStore.MusicVolume = musicVolume;
            ApplyAudioSettings();
        }

        private void ApplyAudioSettings()
        {
            if (_audioSource != null)
            {
                _audioSource.mute = IsMuted;
            }

            if (_coinSource != null)
            {
                _coinSource.mute = IsMuted;
            }

            if (_musicSource != null)
            {
                _musicSource.mute = IsMuted;
                _musicSource.volume = musicVolume;
            }
        }

        private void Awake()
        {
            masterVolume = GameSettingsStore.SfxVolume;
            musicVolume = GameSettingsStore.MusicVolume;
            IsMuted = GameSettingsStore.IsMuted;

            // Создаём отдельный дочерний эмиттер для воспроизведения 3D-звука в пространстве.
            // Ни в коем случае нельзя перемещать собственный transform (MR), иначе при черчении
            // рун и проигрывании звуков весь верстак и его элементы смещаются вслед за пальцем!
            GameObject emitterObj = new GameObject("AudioEmitter");
            emitterObj.transform.SetParent(transform, false);
            _audioSource = emitterObj.AddComponent<AudioSource>();
            _audioSource.playOnAwake = false;
            _audioSource.spatialBlend = 1f;
            _audioSource.rolloffMode = AudioRolloffMode.Linear;
            _audioSource.minDistance = 0.2f;
            _audioSource.maxDistance = 5f;

            GameObject coinObj = new GameObject("CoinEmitter");
            coinObj.transform.SetParent(transform, false);
            _coinSource = coinObj.AddComponent<AudioSource>();
            _coinSource.playOnAwake = false;
            _coinSource.spatialBlend = 1f;
            _coinSource.rolloffMode = AudioRolloffMode.Linear;
            _coinSource.minDistance = 0.2f;
            _coinSource.maxDistance = 5f;

            GameObject musicObj = new GameObject("MusicEmitter");
            musicObj.transform.SetParent(transform, false);
            _musicSource = musicObj.AddComponent<AudioSource>();
            _musicSource.playOnAwake = false;
            _musicSource.loop = true;
            _musicSource.spatialBlend = 0f;

            ApplyAudioSettings();
            InitializeClips();
        }

        private void Start()
        {
            if (playMusicOnStart && musicClip != null && _musicSource != null)
            {
                _musicSource.clip = musicClip;
                ApplyAudioSettings();
                _musicSource.Play();
            }
        }

        private void InitializeClips()
        {
            if (successClip == null)
            {
                successClip = GenerateSuccessChime();
            }

            if (failureClip == null)
            {
                failureClip = GenerateFailureFizzle();
            }

            if (coinClip == null)
            {
                coinClip = GenerateCoinPing();
            }

            if (strokeTickClip == null)
            {
                strokeTickClip = GenerateStrokeTick();
            }

            if (purchaseClip == null)
            {
                purchaseClip = GeneratePurchaseChirp();
            }
        }

        public void PlaySuccess(Vector3? position = null)
        {
            PlayOneShot(successClip, position, masterVolume);
        }

        public void PlayFailure(Vector3? position = null)
        {
            PlayOneShot(failureClip, position, masterVolume * 0.9f);
        }

        public void PlayCoin(Vector3? position = null)
        {
            PlayOneShot(coinClip, position, masterVolume * 0.8f);
        }

        /// <summary>
        /// Характерный каскадный звон рассыпавшихся золотых монет из портала с разбросом высоты тона.
        /// </summary>
        public void PlayCoinCascade(Vector3? position = null)
        {
            if (coinClip == null || _coinSource == null || IsMuted)
            {
                return;
            }

            StartCoroutine(CoinCascadeRoutine(position));
        }

        private System.Collections.IEnumerator CoinCascadeRoutine(Vector3? position)
        {
            float[] pitches = { 0.95f, 1.04f, 1.12f, 1.18f };
            float[] delays = { 0f, 0.11f, 0.14f, 0.18f };

            if (position.HasValue && _coinSource != null)
            {
                _coinSource.transform.position = position.Value;
            }

            for (int i = 0; i < pitches.Length; i++)
            {
                if (delays[i] > 0f)
                {
                    yield return new WaitForSeconds(delays[i]);
                }

                if (_coinSource == null || coinClip == null || IsMuted)
                {
                    yield break;
                }

                _coinSource.pitch = pitches[i];
                _coinSource.PlayOneShot(coinClip, masterVolume * (0.85f - i * 0.12f));
            }
        }

        public void PlayPurchase(Vector3? position = null)
        {
            PlayOneShot(purchaseClip, position, masterVolume * 0.75f);
        }

        /// <summary>
        /// Звук искры при добавлении новой точки штриха. Ограничен по частоте,
        /// чтобы не шуметь при быстром движении руки.
        /// </summary>
        public void PlayStrokeSpark(Vector3? position = null)
        {
            if (Time.time - _lastStrokeSoundTime < 0.05f)
            {
                return;
            }

            _lastStrokeSoundTime = Time.time;
            PlayOneShot(strokeTickClip, position, strokeVolume);
        }

        private void PlayOneShot(AudioClip clip, Vector3? position, float volume)
        {
            if (clip == null || _audioSource == null)
            {
                return;
            }

            if (position.HasValue)
            {
                _audioSource.transform.position = position.Value;
            }

            _audioSource.PlayOneShot(clip, volume);
        }

        // ================= Процедурный синтез аудио =================

        /// <summary>Мажорный перезвон (C5, E5, G5, C6) с колокольным затуханием.</summary>
        private static AudioClip GenerateSuccessChime()
        {
            const float duration = 0.7f;
            int totalSamples = Mathf.FloorToInt(SampleRate * duration);
            float[] samples = new float[totalSamples];

            float[] freqs = { 523.25f, 659.25f, 783.99f, 1046.50f };
            float[] delays = { 0.0f, 0.08f, 0.16f, 0.24f };

            for (int i = 0; i < totalSamples; i++)
            {
                float t = i / (float)SampleRate;
                float sample = 0f;

                for (int n = 0; n < freqs.Length; n++)
                {
                    float noteT = t - delays[n];
                    if (noteT > 0f)
                    {
                        float decay = Mathf.Exp(-noteT * 5f);
                        // Основной тон + легкий обертон (колокол)
                        float wave = Mathf.Sin(2f * Mathf.PI * freqs[n] * noteT) * 0.7f +
                                     Mathf.Sin(4f * Mathf.PI * freqs[n] * noteT) * 0.3f;
                        sample += wave * decay * 0.25f;
                    }
                }

                samples[i] = Mathf.Clamp(sample, -1f, 1f);
            }

            AudioClip clip = AudioClip.Create("Generated_SuccessChime", totalSamples, 1, SampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        /// <summary>Шипящий спадающий диссонанс (пшик / осечка крафта).</summary>
        private static AudioClip GenerateFailureFizzle()
        {
            const float duration = 0.45f;
            int totalSamples = Mathf.FloorToInt(SampleRate * duration);
            float[] samples = new float[totalSamples];

            var random = new System.Random(1337);

            for (int i = 0; i < totalSamples; i++)
            {
                float t = i / (float)SampleRate;
                float progress = t / duration;

                // Спад частоты от 280 Гц до 70 Гц
                float freq = Mathf.Lerp(280f, 70f, progress);
                float tone = Mathf.Sin(2f * Mathf.PI * freq * t) * 0.4f;

                // Белый шум для шипения
                float noise = ((float)random.NextDouble() * 2f - 1f) * 0.3f;

                float envelope = Mathf.Exp(-progress * 4f);
                samples[i] = (tone + noise) * envelope * 0.6f;
            }

            AudioClip clip = AudioClip.Create("Generated_FailureFizzle", totalSamples, 1, SampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        /// <summary>Чистый звонкий металлический щелчок монеты (два высоких тона).</summary>
        private static AudioClip GenerateCoinPing()
        {
            const float duration = 0.35f;
            int totalSamples = Mathf.FloorToInt(SampleRate * duration);
            float[] samples = new float[totalSamples];

            for (int i = 0; i < totalSamples; i++)
            {
                float t = i / (float)SampleRate;
                float progress = t / duration;

                // Интервал квинты на высоких частотах
                float tone1 = Mathf.Sin(2f * Mathf.PI * 1760f * t) * 0.6f;
                float tone2 = Mathf.Sin(2f * Mathf.PI * 2640f * t) * 0.4f;

                float envelope = Mathf.Exp(-progress * 9f);
                samples[i] = (tone1 + tone2) * envelope * 0.5f;
            }

            AudioClip clip = AudioClip.Create("Generated_CoinPing", totalSamples, 1, SampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        /// <summary>Короткий магический щелчок-искра при черчении руны (15 мс).</summary>
        private static AudioClip GenerateStrokeTick()
        {
            const float duration = 0.035f;
            int totalSamples = Mathf.FloorToInt(SampleRate * duration);
            float[] samples = new float[totalSamples];

            for (int i = 0; i < totalSamples; i++)
            {
                float t = i / (float)SampleRate;
                float progress = t / duration;

                float tone = Mathf.Sin(2f * Mathf.PI * 1320f * t);
                float envelope = (1f - progress) * (1f - progress);

                samples[i] = tone * envelope * 0.25f;
            }

            AudioClip clip = AudioClip.Create("Generated_StrokeTick", totalSamples, 1, SampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        /// <summary>Мягкий восходящий звук покупки/появления предмета.</summary>
        private static AudioClip GeneratePurchaseChirp()
        {
            const float duration = 0.2f;
            int totalSamples = Mathf.FloorToInt(SampleRate * duration);
            float[] samples = new float[totalSamples];

            for (int i = 0; i < totalSamples; i++)
            {
                float t = i / (float)SampleRate;
                float progress = t / duration;

                float freq = Mathf.Lerp(400f, 880f, progress);
                float tone = Mathf.Sin(2f * Mathf.PI * freq * t);
                float envelope = Mathf.Sin(Mathf.PI * progress);

                samples[i] = tone * envelope * 0.35f;
            }

            AudioClip clip = AudioClip.Create("Generated_PurchaseChirp", totalSamples, 1, SampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }
    }
}
