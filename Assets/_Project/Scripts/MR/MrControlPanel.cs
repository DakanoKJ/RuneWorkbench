using RuneWorkbench.Core;
using TMPro;
using UnityEngine;

namespace RuneWorkbench.MR
{
    /// <summary>
    /// Компактная деревянная панель управления верстаком в MR:
    /// пауза/старт сессии, переключение звука, перестановка стола и выход из приложения.
    /// Располагается у дальнего левого края зоны, не перекрывая черчение и портал.
    /// </summary>
    public sealed class MrControlPanel : MonoBehaviour
    {
        [SerializeField] private GameSession session;
        [SerializeField] private WorkbenchArea area;
        [SerializeField] private WorkbenchSetup setup;
        [SerializeField] private new WorkbenchAudio audio;
        [SerializeField] private LeftHandSettingsMenu settingsMenu;
        [SerializeField] private Transform panelRoot;

        [Header("Кнопки управления")]
        [SerializeField] private FingerButton pauseButton;
        [SerializeField] private TMP_Text pauseLabel;
        [SerializeField] private Renderer pauseButtonRenderer;
        [SerializeField] private FingerButton soundButton;
        [SerializeField] private TMP_Text soundLabel;
        [SerializeField] private Renderer soundButtonRenderer;
        [SerializeField] private FingerButton settingsButton;
        [SerializeField] private FingerButton remarkButton;
        [SerializeField] private FingerButton exitButton;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");

        private static readonly Color PauseIdleColor = new Color(0.20f, 0.36f, 0.52f);
        private static readonly Color PauseActiveColor = new Color(0.84f, 0.50f, 0.08f);
        private static readonly Color SoundOnColor = new Color(0.14f, 0.50f, 0.36f);
        private static readonly Color SoundOffColor = new Color(0.48f, 0.16f, 0.16f);

        private MaterialPropertyBlock _colorBlock;

        [Header("Размещение относительно зоны")]
        [Tooltip("Смещение по горизонтали от центра верстака, метры")]
        [SerializeField] private float sideOffset = 0f;

        [Tooltip("Высота панели над столешницей (чисто над OrderBoard), метры")]
        [SerializeField] private float heightOffset = 0.485f;

        [Tooltip("Отступ за дальний край верстака, метры")]
        [SerializeField] private float depthOffset = 0.08f;

        [Tooltip("Поворот к игроку, градусы")]
        [SerializeField] private float turnToPlayer = 0f;

        private bool _subscribed;
        private bool _lastPaused;
        private bool _lastMuted;

        private void Awake()
        {
            _colorBlock = new MaterialPropertyBlock();

            if (pauseLabel == null && pauseButton != null)
            {
                pauseLabel = pauseButton.GetComponentInChildren<TMP_Text>(true);
            }
            if (pauseButtonRenderer == null && pauseButton != null)
            {
                pauseButtonRenderer = pauseButton.transform.Find("Visual")?.GetComponent<Renderer>();
            }
            if (soundLabel == null && soundButton != null)
            {
                soundLabel = soundButton.GetComponentInChildren<TMP_Text>(true);
            }
            if (soundButtonRenderer == null && soundButton != null)
            {
                soundButtonRenderer = soundButton.transform.Find("Visual")?.GetComponent<Renderer>();
            }
        }

        private void Start()
        {
            if (area != null)
            {
                area.Defined += HandleAreaDefined;
                area.Cleared += HandleAreaCleared;
            }

            if (pauseButton != null)
            {
                pauseButton.Pressed += HandlePausePressed;
            }

            if (soundButton != null)
            {
                soundButton.Pressed += HandleSoundPressed;
            }

            if (remarkButton != null)
            {
                remarkButton.Pressed += HandleRemarkPressed;
            }

            if (settingsButton != null)
            {
                settingsButton.Pressed += HandleSettingsPressed;
            }

            if (exitButton != null)
            {
                exitButton.Pressed += HandleExitPressed;
            }

            GameSettingsStore.SettingsChanged += RefreshLabels;

            _subscribed = true;
            RefreshLabels();
            SetVisible(area != null && area.IsDefined);
        }

        private void OnDestroy()
        {
            if (!_subscribed)
            {
                return;
            }

            GameSettingsStore.SettingsChanged -= RefreshLabels;

            if (area != null)
            {
                area.Defined -= HandleAreaDefined;
                area.Cleared -= HandleAreaCleared;
            }

            if (pauseButton != null)
            {
                pauseButton.Pressed -= HandlePausePressed;
            }

            if (soundButton != null)
            {
                soundButton.Pressed -= HandleSoundPressed;
            }

            if (settingsButton != null)
            {
                settingsButton.Pressed -= HandleSettingsPressed;
            }

            if (remarkButton != null)
            {
                remarkButton.Pressed -= HandleRemarkPressed;
            }

            if (exitButton != null)
            {
                exitButton.Pressed -= HandleExitPressed;
            }
        }

        private void Update()
        {
            bool paused = session != null && session.IsPaused;
            bool muted = audio != null && audio.IsMuted;
            if (paused != _lastPaused || muted != _lastMuted)
            {
                RefreshLabels();
            }
        }

        private void HandleAreaDefined()
        {
            if (panelRoot == null || area == null)
            {
                return;
            }

            Transform zone = area.transform;
            Vector3 local = new Vector3(
                sideOffset,
                heightOffset,
                area.Size.y * 0.5f + depthOffset);

            panelRoot.SetPositionAndRotation(
                zone.TransformPoint(local),
                zone.rotation * Quaternion.Euler(6f, -turnToPlayer, 0f));

            RefreshLabels();
            SetVisible(true);
        }

        private void HandleAreaCleared()
        {
            SetVisible(false);
        }

        private void HandlePausePressed()
        {
            if (session == null)
            {
                return;
            }

            session.IsPaused = !session.IsPaused;
            audio?.PlayPurchase(pauseButton != null ? pauseButton.transform.position : (Vector3?)null);
            RefreshLabels();
        }

        private void HandleSoundPressed()
        {
            if (audio == null)
            {
                return;
            }

            audio.ToggleMute();
            if (!audio.IsMuted)
            {
                audio.PlayPurchase(soundButton != null ? soundButton.transform.position : (Vector3?)null);
            }

            RefreshLabels();
        }

        private void HandleSettingsPressed()
        {
            if (settingsMenu != null)
            {
                settingsMenu.ToggleMenu();
            }
        }

        private void HandleRemarkPressed()
        {
            if (setup == null)
            {
                return;
            }

            audio?.PlayPurchase(remarkButton != null ? remarkButton.transform.position : (Vector3?)null);
            setup.TriggerRemark();
        }

        private void HandleExitPressed()
        {
            Debug.Log("[MrControlPanel] Игрок нажал «Выход» — завершаем приложение.", this);
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private void RefreshLabels()
        {
            bool paused = session != null && session.IsPaused;
            _lastPaused = paused;
            if (pauseLabel != null)
            {
                pauseLabel.text = paused ? "Старт" : "Пауза";
            }
            ApplyButtonColor(pauseButtonRenderer, paused ? PauseActiveColor : PauseIdleColor);

            bool muted = audio != null && audio.IsMuted;
            _lastMuted = muted;
            if (soundLabel != null)
            {
                soundLabel.text = muted ? "Звук: Выкл" : "Звук: Вкл";
            }
            ApplyButtonColor(soundButtonRenderer, muted ? SoundOffColor : SoundOnColor);
        }

        private void ApplyButtonColor(Renderer rend, Color color)
        {
            if (rend == null)
            {
                return;
            }

            if (_colorBlock == null)
            {
                _colorBlock = new MaterialPropertyBlock();
            }

            rend.GetPropertyBlock(_colorBlock);
            _colorBlock.SetColor(BaseColorId, color);
            _colorBlock.SetColor(ColorId, color);
            rend.SetPropertyBlock(_colorBlock);
        }

        private void SetVisible(bool visible)
        {
            if (panelRoot != null)
            {
                panelRoot.gameObject.SetActive(visible);
            }
        }
    }
}
