using System;
using System.Collections;
using RuneWorkbench.Core;
using RuneWorkbench.Core.Data;
using TMPro;
using UnityEngine;

namespace RuneWorkbench.MR
{
    /// <summary>
    /// Пространственный портал отправки заказов: располагается слева от верстака
    /// (зеркально лавке ингредиентов).
    ///
    /// Когда игрок подносит или бросает в портал скрафченный 3D-артефакт (CraftedArtifact),
    /// портал затягивает его в магический вихрь, воспроизводит триумфальный звук
    /// и вспышку частиц, и выплачивает бонус за доставку.
    /// </summary>
    public sealed class DeliveryPortal : MonoBehaviour
    {
        [SerializeField] private GameSession session;
        [SerializeField] private WorkbenchArea area;
        [SerializeField] private new WorkbenchAudio audio;
        [SerializeField] private WorkbenchVfx vfx;

        [Tooltip("Корень всех визуальных объектов портала")]
        [SerializeField] private Transform portalVisual;

        [Tooltip("Вращающееся кольцо портала")]
        [SerializeField] private Transform swirlRing;

        [SerializeField] private TMP_Text portalLabel;

        [Header("Размещение относительно зоны")]
        [Tooltip("Отступ от левого края зоны, метры")]
        [SerializeField] private float sideOffset = 0.2f;

        [Tooltip("Отступ вглубь зоны, метры")]
        [SerializeField] private float depthOffset = 0.12f;

        [Tooltip("Поворот портала к игроку, градусы")]
        [SerializeField] private float turnToPlayer = 35f;

        [Tooltip("Радиус срабатывания захвата артефакта, метры")]
        [SerializeField] private float triggerRadius = 0.13f;

        public event Action<RecipeData, int> ArtifactDelivered;

        private bool _subscribed;

        private void Start()
        {
            if (session == null || !session.IsConfigured)
            {
                enabled = false;
                SetVisible(false);
                return;
            }

            if (area != null)
            {
                area.Defined += HandleAreaDefined;
                area.Cleared += HandleAreaCleared;
            }

            _subscribed = true;
            SetVisible(area != null && area.IsDefined);
        }

        private void OnDestroy()
        {
            if (!_subscribed)
            {
                return;
            }

            if (area != null)
            {
                area.Defined -= HandleAreaDefined;
                area.Cleared -= HandleAreaCleared;
            }
        }

        private void Update()
        {
            if (portalVisual == null || !portalVisual.gameObject.activeSelf)
            {
                return;
            }

            // Мягкое вращение магического кольца портала
            if (swirlRing != null)
            {
                swirlRing.Rotate(Vector3.forward, 60f * Time.deltaTime, Space.Self);
            }

            CheckForArtifacts();
        }

        private void CheckForArtifacts()
        {
            Vector3 center = swirlRing != null ? swirlRing.position : transform.position;
            float radiusSqr = triggerRadius * triggerRadius;

            var artifacts = CraftedArtifact.ActiveArtifacts;
            for (int i = 0; i < artifacts.Count; i++)
            {
                CraftedArtifact artifact = artifacts[i];
                if (artifact == null || artifact.IsBeingDelivered)
                {
                    continue;
                }

                if ((artifact.transform.position - center).sqrMagnitude <= radiusSqr)
                {
                    StartCoroutine(AbsorbArtifactRoutine(artifact, center));
                    break;
                }
            }
        }

        private IEnumerator AbsorbArtifactRoutine(CraftedArtifact artifact, Vector3 portalCenter)
        {
            artifact.IsBeingDelivered = true;

            Rigidbody body = artifact.GetComponent<Rigidbody>();
            if (body != null)
            {
                body.isKinematic = true;
            }

            float duration = 0.35f;
            float elapsed = 0f;
            Vector3 startPos = artifact.transform.position;
            Vector3 startScale = artifact.transform.localScale;

            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / duration);

                if (artifact != null)
                {
                    artifact.transform.position = Vector3.Lerp(startPos, portalCenter, t);
                    artifact.transform.localScale = Vector3.Lerp(startScale, Vector3.zero, t);
                }

                yield return null;
            }

            if (artifact == null)
            {
                yield break;
            }

            RecipeData deliveredRecipe = artifact.Recipe;
            Destroy(artifact.gameObject);

            // Эффекты и звуки успешной доставки
            audio?.PlaySuccess(portalCenter);
            audio?.PlayCoin(portalCenter);
            vfx?.PlaySuccessCeremony(portalCenter);

            // Награда за физическую доставку артефакта клиенту
            int bonus = deliveredRecipe != null ? Mathf.Max(5, deliveredRecipe.currencyReward / 2) : 10;
            if (session != null && session.IsConfigured)
            {
                session.Score.AddCurrency(bonus);
            }

            ArtifactDelivered?.Invoke(deliveredRecipe, bonus);
        }

        private void HandleAreaDefined()
        {
            Transform zone = area.transform;
            Vector3 local = new Vector3(-area.Size.x * 0.5f - sideOffset, 0.08f, -area.Size.y * 0.5f + depthOffset);
            transform.SetPositionAndRotation(zone.TransformPoint(local), zone.rotation * Quaternion.Euler(0f, -turnToPlayer, 0f));

            SetVisible(true);
        }

        private void HandleAreaCleared()
        {
            SetVisible(false);
        }

        private void SetVisible(bool visible)
        {
            if (portalVisual != null)
            {
                portalVisual.gameObject.SetActive(visible);
            }
        }
    }
}
