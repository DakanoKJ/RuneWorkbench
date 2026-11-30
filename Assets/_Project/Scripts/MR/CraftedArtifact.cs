using System;
using System.Collections.Generic;
using Oculus.Interaction;
using Oculus.Interaction.Grab;
using Oculus.Interaction.GrabAPI;
using Oculus.Interaction.HandGrab;
using RuneWorkbench.Core.Data;
using TMPro;
using UnityEngine;

namespace RuneWorkbench.MR
{
    /// <summary>
    /// Физический материализованный артефакт, рождённый в результате крафта на верстаке.
    ///
    /// Парит над столешницей в золотом свечении, пока игрок не возьмёт его рукой.
    /// Поддерживает HandGrab через Meta Interaction SDK. Игрок может взять его,
    /// рассмотреть и опустить в DeliveryPortal для сдачи заказа.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public sealed class CraftedArtifact : MonoBehaviour
    {
        public static readonly List<CraftedArtifact> ActiveArtifacts = new List<CraftedArtifact>();

        [Tooltip("Радиус сферы захвата, метры")]
        [SerializeField] private float grabRadius = 0.055f;

        [Tooltip("Высота подписи над артефактом, метры")]
        [SerializeField] private float labelHeight = 0.07f;

        public RecipeData Recipe { get; private set; }

        private MrGameBridge _bridge;
        private HandGrabInteractable _interactable;
        private Rigidbody _body;
        private bool _isGrabbed;
        private bool _hasBeenGrabbed;
        private Vector3 _initialLocalPos;
        private float _spawnTime;

        public bool IsBeingDelivered { get; set; }

        public void Initialize(RecipeData recipe, MrGameBridge bridge, Material textMaterial, Material artifactMaterial = null)
        {
            Recipe = recipe;
            _bridge = bridge;
            _spawnTime = Time.time;
            _initialLocalPos = transform.position;

            BuildVisual(recipe, artifactMaterial);
            CreateLabel(recipe, textMaterial);
        }

        private void Awake()
        {
            _body = GetComponent<Rigidbody>();
            _body.isKinematic = true;
            _body.useGravity = false;
            _body.interpolation = RigidbodyInterpolation.Interpolate;

            if (GetComponent<Collider>() == null)
            {
                SphereCollider collider = gameObject.AddComponent<SphereCollider>();
                collider.radius = grabRadius;
            }

            Grabbable grabbable = gameObject.AddComponent<Grabbable>();
            grabbable.InjectOptionalRigidbody(_body);

            _interactable = gameObject.AddComponent<HandGrabInteractable>();
            _interactable.InjectAllHandGrabInteractable(
                GrabTypeFlags.Pinch | GrabTypeFlags.Palm,
                _body,
                GrabbingRule.DefaultPinchRule,
                GrabbingRule.DefaultPalmRule);
            _interactable.InjectOptionalPointableElement(grabbable);
            _interactable.InjectOptionalHandGrabPoses(new List<HandGrabPose>());
        }

        private bool _subscribed;

        private void OnEnable()
        {
            if (!ActiveArtifacts.Contains(this))
            {
                ActiveArtifacts.Add(this);
            }

            if (_interactable != null)
            {
                _interactable.WhenSelectingInteractorAdded.Action += HandleGrabbed;
                _interactable.WhenSelectingInteractorRemoved.Action += HandleReleased;
                _subscribed = true;
            }
        }

        private void OnDisable()
        {
            ActiveArtifacts.Remove(this);

            if (_subscribed && _interactable != null)
            {
                _interactable.WhenSelectingInteractorAdded.Action -= HandleGrabbed;
                _interactable.WhenSelectingInteractorRemoved.Action -= HandleReleased;
                _subscribed = false;
            }

            if (_isGrabbed && _bridge != null)
            {
                _bridge.SetGrabActive(false);
            }
        }

        private void Update()
        {
            if (IsBeingDelivered)
            {
                return;
            }

            // Пока предмет ещё ни разу не брали в руку — он мягко покачивается и вращается над верстаком
            if (!_hasBeenGrabbed)
            {
                transform.Rotate(Vector3.up, 35f * Time.deltaTime, Space.World);
                float hoverOffset = Mathf.Sin((Time.time - _spawnTime) * 3f) * 0.015f;
                transform.position = _initialLocalPos + Vector3.up * hoverOffset;
            }
        }

        private void HandleGrabbed(HandGrabInteractor interactor)
        {
            _isGrabbed = true;
            _hasBeenGrabbed = true;
            _bridge?.SetGrabActive(true);
        }

        private void HandleReleased(HandGrabInteractor interactor)
        {
            _isGrabbed = false;
            _bridge?.SetGrabActive(false);

            if (!IsBeingDelivered && _body != null)
            {
                _body.isKinematic = false;
                _body.useGravity = true;
            }
        }

        private void BuildVisual(RecipeData recipe, Material artifactMaterial)
        {
            if (recipe != null && recipe.resultPrefab != null)
            {
                Instantiate(recipe.resultPrefab, transform, false);
                return;
            }

            // Стилизованный артефакт по умолчанию: светящийся кристаллический диск / тотем
            GameObject core = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            core.name = "CoreVisual";
            core.transform.SetParent(transform, false);
            core.transform.localScale = new Vector3(0.06f, 0.04f, 0.06f);

            Collider col = core.GetComponent<Collider>();
            if (col != null)
            {
                Destroy(col);
            }

            Renderer rend = core.GetComponent<Renderer>();
            if (rend != null)
            {
                Material mat = null;
                if (artifactMaterial != null)
                {
                    mat = new Material(artifactMaterial);
                }
                else
                {
                    Shader shader = Shader.Find("Universal Render Pipeline/Lit");
                    if (shader == null)
                    {
                        shader = Shader.Find("Universal Render Pipeline/Unlit");
                    }
                    if (shader != null)
                    {
                        mat = new Material(shader);
                    }
                }

                if (mat != null)
                {
                    mat.color = new Color(1f, 0.82f, 0.35f, 1f); // Тёплый золотой цвет
                    if (mat.HasProperty("_EmissionColor"))
                    {
                        mat.EnableKeyword("_EMISSION");
                        mat.SetColor("_EmissionColor", new Color(0.9f, 0.65f, 0.2f) * 1.5f);
                    }
                    rend.material = mat;
                }
            }
        }

        private void CreateLabel(RecipeData recipe, Material textMaterial)
        {
            GameObject labelObj = new GameObject("Label");
            labelObj.transform.SetParent(transform, false);
            labelObj.transform.localPosition = Vector3.up * labelHeight;

            TextMeshPro tmp = labelObj.AddComponent<TextMeshPro>();
            if (textMaterial != null)
            {
                tmp.fontSharedMaterial = textMaterial;
            }

            tmp.rectTransform.sizeDelta = new Vector2(0.25f, 0.04f);
            tmp.fontSize = 0.16f;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.text = recipe != null ? recipe.displayName : "Артефакт";
        }
    }
}
