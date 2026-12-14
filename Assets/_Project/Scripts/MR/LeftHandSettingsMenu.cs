using RuneWorkbench.Core;
using TMPro;
using UnityEngine;

namespace RuneWorkbench.MR
{
    /// <summary>
    /// Отдельное меню настроек, открываемое жестом меню левой руки (как системное меню Quest —
    /// ладонь левой руки к себе + щипок) или кнопкой «Настройки» на панели управления.
    /// Содержит 3D-ползунки громкости эффектов и музыки, переключатель обучения,
    /// таблицу рекордов, перестановку стола и выход из приложения.
    /// </summary>
    public sealed class LeftHandSettingsMenu : MonoBehaviour
    {
        [SerializeField] private HandTips hands;
        [SerializeField] private Transform head;
        [SerializeField] private GameSession session;
        [SerializeField] private WorkbenchSetup setup;
        [SerializeField] private new WorkbenchAudio audio;
        [SerializeField] private MrGameBridge bridge;
        [SerializeField] private TableStrokeInput strokeInput;
        [SerializeField] private Transform menuRoot;

        [Header("Ползунки и кнопки")]
        [SerializeField] private FingerSlider sfxSlider;
        [SerializeField] private FingerSlider musicSlider;
        [SerializeField] private FingerButton tutorialButton;
        [SerializeField] private TMP_Text tutorialLabel;
        [SerializeField] private TMP_Text statsLabel;
        [SerializeField] private FingerButton remarkButton;
        [SerializeField] private FingerButton closeButton;
        [SerializeField] private FingerButton exitButton;

        [Header("Размещение перед игроком")]
        [SerializeField] private float distanceFromHead = 0.46f;
        [SerializeField] private float belowEyesOffset = 0.08f;

        public bool IsOpen => menuRoot != null && menuRoot.gameObject.activeSelf;
        public Transform MenuRoot => menuRoot;

        private float _gestureHoldTime;
        private bool _gestureTriggered;
        private float _gestureCooldownUntil;
        private bool _pausedByMenu;
        private bool _subscribed;

        private void Awake()
        {
            if (tutorialLabel == null && tutorialButton != null)
            {
                tutorialLabel = tutorialButton.GetComponentInChildren<TMP_Text>(true);
            }
        }

        private void Start()
        {
            if (sfxSlider != null) sfxSlider.ValueChanged += HandleSfxChanged;
            if (musicSlider != null) musicSlider.ValueChanged += HandleMusicChanged;
            if (tutorialButton != null) tutorialButton.Pressed += HandleTutorialToggled;
            if (remarkButton != null) remarkButton.Pressed += HandleRemarkPressed;
            if (closeButton != null) closeButton.Pressed += CloseMenu;
            if (exitButton != null) exitButton.Pressed += HandleExitPressed;

            _subscribed = true;
            if (menuRoot != null)
            {
                menuRoot.gameObject.SetActive(false);
            }
        }

        private void OnDestroy()
        {
            if (!_subscribed)
            {
                return;
            }

            if (sfxSlider != null) sfxSlider.ValueChanged -= HandleSfxChanged;
            if (musicSlider != null) musicSlider.ValueChanged -= HandleMusicChanged;
            if (tutorialButton != null) tutorialButton.Pressed -= HandleTutorialToggled;
            if (remarkButton != null) remarkButton.Pressed -= HandleRemarkPressed;
            if (closeButton != null) closeButton.Pressed -= CloseMenu;
            if (exitButton != null) exitButton.Pressed -= HandleExitPressed;
        }

        private void Update()
        {
            if (hands == null || setup == null || !setup.IsReady)
            {
                return;
            }

            // Не реагируем на жест, если игрок держит предмет/ручку окна или чертит руну
            if ((bridge != null && bridge.IsGrabActive) || (strokeInput != null && strokeInput.IsDrawing))
            {
                _gestureHoldTime = 0f;
                _gestureTriggered = false;
                return;
            }

            // Мгновенное срабатывание официального жеста меню левой руки Quest (иконка ≡ + щипок -> OVRInput.Button.Start)
            if (Time.time >= _gestureCooldownUntil && hands.WasLeftHandMenuTriggered())
            {
                _gestureTriggered = true;
                _gestureCooldownUntil = Time.time + 1.0f;
                ToggleMenu();
                return;
            }

            bool gestureNow = hands.IsLeftHandMenuGesture(head);
            if (!gestureNow)
            {
                _gestureHoldTime = 0f;
                _gestureTriggered = false;
                return;
            }

            if (_gestureTriggered || Time.time < _gestureCooldownUntil)
            {
                return;
            }

            // Запасное срабатывание при коротком удержании щипка во время SystemGesture (0.15 с)
            _gestureHoldTime += Time.deltaTime;
            if (_gestureHoldTime >= 0.15f)
            {
                _gestureTriggered = true;
                _gestureCooldownUntil = Time.time + 1.0f;
                ToggleMenu();
            }
        }

        public void ToggleMenu()
        {
            if (IsOpen)
            {
                CloseMenu();
            }
            else
            {
                OpenMenu();
            }
        }

        public void OpenMenu()
        {
            if (menuRoot == null)
            {
                return;
            }

            PlaceInFrontOfHead();
            SyncControls();
            sfxSlider?.BlockInputFor(0.45f);
            musicSlider?.BlockInputFor(0.45f);
            menuRoot.gameObject.SetActive(true);

            if (session != null && !session.IsPaused)
            {
                session.IsPaused = true;
                _pausedByMenu = true;
            }
            else
            {
                _pausedByMenu = false;
            }

            audio?.PlayPurchase(menuRoot.position);
        }

        public void CloseMenu()
        {
            if (menuRoot == null || !menuRoot.gameObject.activeSelf)
            {
                return;
            }

            menuRoot.gameObject.SetActive(false);

            if (_pausedByMenu && session != null)
            {
                session.IsPaused = false;
                _pausedByMenu = false;
            }

            audio?.PlayPurchase(menuRoot.position);
        }

        private void PlaceInFrontOfHead()
        {
            if (head == null)
            {
                return;
            }

            Vector3 forward = Vector3.ProjectOnPlane(head.forward, Vector3.up);
            if (forward.sqrMagnitude < 0.001f)
            {
                forward = Vector3.forward;
            }
            forward.Normalize();

            Vector3 pos = head.position + forward * distanceFromHead + Vector3.down * belowEyesOffset;
            Quaternion rot = Quaternion.LookRotation(pos - head.position, Vector3.up);
            menuRoot.SetPositionAndRotation(pos, rot);
        }

        private void SyncControls()
        {
            if (sfxSlider != null)
            {
                sfxSlider.SetValueWithoutNotify(audio != null ? audio.SfxVolume : GameSettingsStore.SfxVolume);
            }

            if (musicSlider != null)
            {
                musicSlider.SetValueWithoutNotify(audio != null ? audio.MusicVolume : GameSettingsStore.MusicVolume);
            }

            if (tutorialLabel != null)
            {
                tutorialLabel.text = GameSettingsStore.TutorialEnabled ? "Обучение: Вкл" : "Обучение: Выкл";
            }

            if (statsLabel != null)
            {
                statsLabel.text = $"Рекорд монет: {GameSettingsStore.BestCurrency}   ·   Заказов: {GameSettingsStore.BestOrders}";
            }
        }

        private void HandleSfxChanged(float value)
        {
            if (audio != null)
            {
                if (audio.IsMuted && value > 0.02f)
                {
                    audio.SetMuted(false);
                }
                audio.SetSfxVolume(value);
                audio.PlayStrokeSpark(sfxSlider != null ? sfxSlider.transform.position : (Vector3?)null);
            }
            else
            {
                GameSettingsStore.SfxVolume = value;
            }
        }

        private void HandleMusicChanged(float value)
        {
            if (audio != null)
            {
                if (audio.IsMuted && value > 0.02f)
                {
                    audio.SetMuted(false);
                }
                audio.SetMusicVolume(value);
            }
            else
            {
                GameSettingsStore.MusicVolume = value;
            }
        }

        private void HandleTutorialToggled()
        {
            GameSettingsStore.TutorialEnabled = !GameSettingsStore.TutorialEnabled;
            audio?.PlayPurchase(tutorialButton != null ? tutorialButton.transform.position : (Vector3?)null);
            SyncControls();
        }

        private void HandleRemarkPressed()
        {
            _pausedByMenu = false;
            if (menuRoot != null)
            {
                menuRoot.gameObject.SetActive(false);
            }
            setup?.TriggerRemark();
        }

        private void HandleExitPressed()
        {
            Debug.Log("[LeftHandSettingsMenu] Игрок нажал «Выход» в меню настроек.", this);
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
