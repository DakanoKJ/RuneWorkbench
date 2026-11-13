using System;
using System.Collections.Generic;
using RuneWorkbench.Core;
using RuneWorkbench.Core.Data;
using TMPro;
using UnityEngine;

namespace RuneWorkbench.MR
{
    /// <summary>
    /// Лавка справа от верстака: список ингредиентов с ценами и кнопкой
    /// «Купить» у каждого, кошелёк и возврат покупок. Купленное сразу
    /// ложится на верстак.
    ///
    /// Сама раскладка кнопок собирается генератором сцены; здесь лавка
    /// только встаёт рядом с размеченной зоной и показывает, что по карману.
    /// </summary>
    public sealed class IngredientShop : MonoBehaviour
    {
        [Serializable]
        public sealed class Slot
        {
            public IngredientData ingredient;
            public FingerButton button;
            [Tooltip("Название и цена — приглушаются, когда не хватает монет")]
            public TMP_Text label;
        }

        [SerializeField] private GameSession session;
        [SerializeField] private MrGameBridge bridge;
        [SerializeField] private WorkbenchArea area;

        [Tooltip("Всё, что двигается вместе с лавкой")]
        [SerializeField] private Transform shelf;

        [SerializeField] private List<Slot> slots = new List<Slot>();

        [Tooltip("Убирает с верстака всё купленное и возвращает монеты")]
        [SerializeField] private FingerButton returnButton;

        [SerializeField] private TMP_Text wallet;

        [Header("Размещение")]
        [Tooltip("Отступ от правого края зоны до центра лавки, метры")]
        [SerializeField] private float sideOffset = 0.2f;

        [Tooltip("Отступ от ближнего края зоны вглубь стола, метры")]
        [SerializeField] private float depthOffset = 0.12f;

        [Tooltip("Поворот к игроку, градусы: лавка стоит сбоку и смотрит на него")]
        [SerializeField] private float turnToPlayer = 35f;

        private static readonly Color Affordable = Color.white;
        private static readonly Color TooExpensive = new Color(0.55f, 0.55f, 0.6f);

        private readonly List<Action> _buyHandlers = new List<Action>();
        private bool _subscribed;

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

            if (returnButton != null)
            {
                returnButton.Pressed += bridge.ReturnAll;
            }

            session.Score.CurrencyChanged += HandleScoreChanged;
            session.Score.ReputationChanged += HandleScoreChanged;
            session.Restarted += Refresh;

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

            if (returnButton != null)
            {
                returnButton.Pressed -= bridge.ReturnAll;
            }

            session.Score.CurrencyChanged -= HandleScoreChanged;
            session.Score.ReputationChanged -= HandleScoreChanged;
            session.Restarted -= Refresh;

            if (area != null)
            {
                area.Defined -= HandleAreaDefined;
                area.Cleared -= HandleAreaCleared;
            }
        }

        /// <summary>
        /// Справа от зоны, у ближней её части, развёрнута к игроку: дотянуться
        /// можно, не вставая, и рука не задевает кнопки, пока чертит руну.
        /// </summary>
        private void HandleAreaDefined()
        {
            Transform zone = area.transform;
            Vector3 local = new Vector3(area.Size.x * 0.5f + sideOffset, 0f, -area.Size.y * 0.5f + depthOffset);
            shelf.SetPositionAndRotation(zone.TransformPoint(local), zone.rotation * Quaternion.Euler(0f, turnToPlayer, 0f));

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

        /// <summary>То, на что не хватает монет, приглушено — видно ещё до нажатия.</summary>
        private void Refresh()
        {
            if (!_subscribed)
            {
                return;
            }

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
                wallet.text = "Лавка · монеты: " + session.Score.Currency;
            }
        }
    }
}
