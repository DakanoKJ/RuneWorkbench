using System;
using System.Collections.Generic;
using RuneWorkbench.Core;
using RuneWorkbench.Core.Data;
using TMPro;
using UnityEngine;

namespace RuneWorkbench.MR
{
    /// <summary>
    /// Эргономичная лавка справа от верстака: быстрые кнопки «Купить» с автоповтором при удержании,
    /// живые вращающиеся 3D-образцы на витрине (можно брать щипком прямо с полки!), возврат покупок
    /// и блок улучшений мастерской (Песочные часы, Магнитный вихрь, +1 Репутация).
    /// </summary>
    public sealed class IngredientShop : MonoBehaviour
    {
        private const int TimeUpgradeCost = 35;
        private const int MaxTimeUpgrades = 2;
        private const int PortalUpgradeCost = 40;
        private const int RepUpgradeCost = 50;

        [Serializable]
        public sealed class Slot
        {
            public IngredientData ingredient;
            public FingerButton button;
            [Tooltip("Название и цена — приглушаются, когда не хватает монет")]
            public TMP_Text label;
            [Tooltip("Мини-3D-модель ингредиента на витрине лавки (вращается и покупается щипком)")]
            public Transform displayModel;
        }

        [SerializeField] private GameSession session;
        [SerializeField] private MrGameBridge bridge;
        [SerializeField] private WorkbenchArea area;
        [SerializeField] private HandTips hands;
        [SerializeField] private DeliveryPortal portal;
        [SerializeField] private new WorkbenchAudio audio;

        [Tooltip("Всё, что двигается вместе с лавкой")]
        [SerializeField] private Transform shelf;

        [SerializeField] private List<Slot> slots = new List<Slot>();

        [Tooltip("Убирает с верстака всё купленное и возвращает монеты")]
        [SerializeField] private FingerButton returnButton;

        [SerializeField] private TMP_Text wallet;

        [Header("Улучшения мастерской")]
        [SerializeField] private FingerButton upgradeTimeButton;
        [SerializeField] private TMP_Text upgradeTimeLabel;
        [SerializeField] private FingerButton upgradePortalButton;
        [SerializeField] private TMP_Text upgradePortalLabel;
        [SerializeField] private FingerButton upgradeRepButton;
        [SerializeField] private TMP_Text upgradeRepLabel;

        [Header("Эргономичное размещение")]
        [Tooltip("Отступ от правого края зоны до центра лавки, метры")]
        [SerializeField] private float sideOffset = 0.22f;

        [Tooltip("Отступ от ближнего края зоны вглубь стола, метры")]
        [SerializeField] private float depthOffset = 0.10f;

        [Tooltip("Поворот к игроку, градусы")]
        [SerializeField] private float turnToPlayer = 26f;

        [Tooltip("Мягкий наклон полки назад, чтобы кисть отдыхала ближе к столу, градусы")]
        [SerializeField] private float ergonomicTiltBack = 10f;

        private static readonly Color Affordable = new Color(0.98f, 0.94f, 0.85f);
        private static readonly Color TooExpensive = new Color(0.55f, 0.52f, 0.50f);

        private readonly List<Action> _buyHandlers = new List<Action>();
        private bool _subscribed;
        private int _timeUpgradeLevel;
        private bool _portalUpgraded;
        private float _shelfPinchCooldownUntil;

        private void Start()
        {
            if (session == null || !session.IsConfigured || bridge == null)
            {
                enabled = false;
                SetVisible(false);
                return;
            }

            for (int i = 0; i < slots.Count; i++)
            {
                Slot slot = slots[i];
                Action handler = () => bridge.TryBuy(slot.ingredient);
                _buyHandlers.Add(handler);

                if (slot.button != null)
                {
                    slot.button.Pressed += handler;
                }
            }

            if (returnButton != null) returnButton.Pressed += bridge.ReturnAll;
            if (upgradeTimeButton != null) upgradeTimeButton.Pressed += HandleBuyTimeUpgrade;
            if (upgradePortalButton != null) upgradePortalButton.Pressed += HandleBuyPortalUpgrade;
            if (upgradeRepButton != null) upgradeRepButton.Pressed += HandleBuyRepUpgrade;

            session.Score.CurrencyChanged += HandleScoreChanged;
            session.Score.ReputationChanged += HandleScoreChanged;
            session.Restarted += HandleRestarted;

            if (area != null)
            {
                area.Defined += HandleAreaDefined;
                area.Cleared += HandleAreaCleared;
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

            for (int i = 0; i < slots.Count; i++)
            {
                if (slots[i].button != null)
                {
                    slots[i].button.Pressed -= _buyHandlers[i];
                }
            }

            if (returnButton != null) returnButton.Pressed -= bridge.ReturnAll;
            if (upgradeTimeButton != null) upgradeTimeButton.Pressed -= HandleBuyTimeUpgrade;
            if (upgradePortalButton != null) upgradePortalButton.Pressed -= HandleBuyPortalUpgrade;
            if (upgradeRepButton != null) upgradeRepButton.Pressed -= HandleBuyRepUpgrade;

            session.Score.CurrencyChanged -= HandleScoreChanged;
            session.Score.ReputationChanged -= HandleScoreChanged;
            session.Restarted -= HandleRestarted;

            if (area != null)
            {
                area.Defined -= HandleAreaDefined;
                area.Cleared -= HandleAreaCleared;
            }
        }

        private void Update()
        {
            if (shelf == null || !shelf.gameObject.activeSelf)
            {
                return;
            }

            float dt = Time.deltaTime;
            for (int i = 0; i < slots.Count; i++)
            {
                Transform model = slots[i].displayModel;
                if (model != null)
                {
                    model.Rotate(Vector3.up, 34f * dt, Space.Self);
                }
            }

            // Покупка прямо с 3D-витрины щипком (удобная альтернатива кнопке!)
            if (hands != null && Time.time >= _shelfPinchCooldownUntil && (bridge == null || !bridge.IsGrabActive))
            {
                if (hands.TryGetPinch(out Vector3 pinchPos))
                {
                    const float grabDistSqr = 0.052f * 0.052f;
                    for (int i = 0; i < slots.Count; i++)
                    {
                        Transform model = slots[i].displayModel;
                        if (model != null && (model.position - pinchPos).sqrMagnitude <= grabDistSqr)
                        {
                            _shelfPinchCooldownUntil = Time.time + 0.42f;
                            bridge.TryBuy(slots[i].ingredient);
                            break;
                        }
                    }
                }
            }
        }

        private void HandleBuyTimeUpgrade()
        {
            if (_timeUpgradeLevel >= MaxTimeUpgrades || session == null || !session.IsConfigured)
            {
                return;
            }

            if (!session.Score.TrySpend(TimeUpgradeCost))
            {
                audio?.PlayFailure(upgradeTimeButton != null ? upgradeTimeButton.transform.position : (Vector3?)null);
                return;
            }

            _timeUpgradeLevel++;
            session.Orders.BonusOrderTimeSeconds += 15f;
            session.Orders.Current?.AddTime(15f);
            audio?.PlaySuccess(upgradeTimeButton != null ? upgradeTimeButton.transform.position : (Vector3?)null);
            Refresh();
        }

        private void HandleBuyPortalUpgrade()
        {
            if (_portalUpgraded || session == null || !session.IsConfigured || portal == null)
            {
                return;
            }

            if (!session.Score.TrySpend(PortalUpgradeCost))
            {
                audio?.PlayFailure(upgradePortalButton != null ? upgradePortalButton.transform.position : (Vector3?)null);
                return;
            }

            _portalUpgraded = true;
            portal.EnableMagneticBoost();
            audio?.PlaySuccess(upgradePortalButton != null ? upgradePortalButton.transform.position : (Vector3?)null);
            Refresh();
        }

        private void HandleBuyRepUpgrade()
        {
            if (session == null || !session.IsConfigured)
            {
                return;
            }

            if (session.Score.Currency < RepUpgradeCost)
            {
                audio?.PlayFailure(upgradeRepButton != null ? upgradeRepButton.transform.position : (Vector3?)null);
                return;
            }

            if (session.Score.RestoreReputation(1))
            {
                session.Score.TrySpend(RepUpgradeCost);
                audio?.PlaySuccess(upgradeRepButton != null ? upgradeRepButton.transform.position : (Vector3?)null);
                Refresh();
            }
            else
            {
                audio?.PlayFailure(upgradeRepButton != null ? upgradeRepButton.transform.position : (Vector3?)null);
            }
        }

        private void HandleRestarted()
        {
            _timeUpgradeLevel = 0;
            _portalUpgraded = false;
            Refresh();
        }

        private void HandleAreaDefined()
        {
            Transform zone = area.transform;
            Vector3 local = new Vector3(area.Size.x * 0.5f + sideOffset, 0.045f, -area.Size.y * 0.5f + depthOffset);
            Quaternion rot = zone.rotation * Quaternion.Euler(-ergonomicTiltBack, turnToPlayer, 0f);
            shelf.SetPositionAndRotation(zone.TransformPoint(local), rot);

            SetVisible(true);
            Refresh();
        }

        private void HandleAreaCleared()
        {
            SetVisible(false);
        }

        private void HandleScoreChanged(int value)
        {
            Refresh();
        }

        private void SetVisible(bool visible)
        {
            if (shelf != null)
            {
                shelf.gameObject.SetActive(visible);
            }
        }

        private void Refresh()
        {
            if (!_subscribed)
            {
                return;
            }

            int coins = session.Score.Currency;

            for (int i = 0; i < slots.Count; i++)
            {
                Slot slot = slots[i];
                if (slot.label == null || slot.ingredient == null)
                {
                    continue;
                }

                slot.label.text = slot.ingredient.displayName +
                                  "\n<size=80%>" + slot.ingredient.price + " мон.</size>";
                slot.label.color = bridge.CanAfford(slot.ingredient) ? Affordable : TooExpensive;
            }

            if (wallet != null)
            {
                wallet.text = "Лавка · монеты: " + coins;
            }

            if (upgradeTimeLabel != null)
            {
                upgradeTimeLabel.text = _timeUpgradeLevel >= MaxTimeUpgrades
                    ? "+15с · МАКС"
                    : $"+15с ({TimeUpgradeCost})";
                upgradeTimeLabel.color = (_timeUpgradeLevel < MaxTimeUpgrades && coins >= TimeUpgradeCost) ? Color.white : TooExpensive;
            }

            if (upgradePortalLabel != null)
            {
                upgradePortalLabel.text = _portalUpgraded
                    ? "Магнит · ДА"
                    : $"Магнит ({PortalUpgradeCost})";
                upgradePortalLabel.color = (!_portalUpgraded && coins >= PortalUpgradeCost) ? Color.white : TooExpensive;
            }

            if (upgradeRepLabel != null)
            {
                upgradeRepLabel.text = $"+1 Реп ({RepUpgradeCost})";
                upgradeRepLabel.color = coins >= RepUpgradeCost ? Color.white : TooExpensive;
            }
        }
    }
}
