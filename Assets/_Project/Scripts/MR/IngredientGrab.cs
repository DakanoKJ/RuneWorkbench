using System.Collections.Generic;
using Oculus.Interaction;
using Oculus.Interaction.Grab;
using Oculus.Interaction.GrabAPI;
using Oculus.Interaction.HandGrab;
using RuneWorkbench.Core.Data;
using UnityEngine;

namespace RuneWorkbench.MR
{
    /// <summary>
    /// Делает предмет на верстаке хватаемым рукой через Meta Interaction SDK.
    /// Пока предмет в руке, черчение рун приостановлено — иначе щипок заодно
    /// чертил бы руну по столу.
    ///
    /// Отпущенный над рабочей зоной предмет остаётся в наборе. Отпущенный мимо —
    /// уходит с верстака, а монеты за него возвращаются (как «Вернуть покупки»,
    /// но для одного предмета). Состав верстака по-прежнему хранит MrGameBridge.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public sealed class IngredientGrab : MonoBehaviour
    {
        [Tooltip("Радиус зоны захвата вокруг предмета, метры")]
        [SerializeField] private float grabRadius = 0.045f;

        private MrGameBridge _bridge;
        private WorkbenchArea _area;
        private IngredientData _ingredient;
        private HandGrabInteractable _interactable;
        private bool _isGrabbed;
        private bool _subscribed;

        /// <summary>Вызывается сразу после создания предмета WorkbenchItems.</summary>
        public void Initialize(IngredientData ingredient, MrGameBridge bridge, WorkbenchArea area)
        {
            _ingredient = ingredient;
            _bridge = bridge;
            _area = area;

            if (ingredient != null && ingredient.visualScale > 1f)
            {
                SphereCollider col = GetComponent<SphereCollider>();
                if (col != null)
                {
                    col.radius = grabRadius * ingredient.visualScale;
                }
            }
        }

        private void Awake()
        {
            Rigidbody body = GetComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            body.interpolation = RigidbodyInterpolation.Interpolate;

            // HandGrabInteractable берёт все коллайдеры в иерархии Rigidbody.
            // У моделей из FBX коллайдеров нет, поэтому зона захвата — сфера
            // на корне предмета; её размер совпадает с ячейкой раскладки.
            if (GetComponent<Collider>() == null)
            {
                SphereCollider collider = gameObject.AddComponent<SphereCollider>();
                collider.radius = grabRadius;
            }

            Grabbable grabbable = gameObject.AddComponent<Grabbable>();
            grabbable.InjectOptionalRigidbody(body);

            _interactable = gameObject.AddComponent<HandGrabInteractable>();
            _interactable.InjectAllHandGrabInteractable(
                GrabTypeFlags.Pinch,
                body,
                GrabbingRule.DefaultPinchRule,
                GrabbingRule.DefaultPalmRule);
            _interactable.InjectOptionalPointableElement(grabbable);

            // Без эталонных поз HandGrab gates score считает по коллайдерам —
            // для мелких предметов этого достаточно и не требует Blender-поз.
            _interactable.InjectOptionalHandGrabPoses(new List<HandGrabPose>());
        }

        private void OnEnable()
        {
            if (_interactable == null)
            {
                return;
            }

            _interactable.WhenSelectingInteractorAdded.Action += HandleGrabbed;
            _interactable.WhenSelectingInteractorRemoved.Action += HandleReleased;
            _subscribed = true;
        }

        private void OnDisable()
        {
            if (!_subscribed)
            {
                return;
            }

            _interactable.WhenSelectingInteractorAdded.Action -= HandleGrabbed;
            _interactable.WhenSelectingInteractorRemoved.Action -= HandleReleased;
            _subscribed = false;

            if (_isGrabbed)
            {
                _isGrabbed = false;
                _bridge?.SetGrabActive(false);
            }
        }

        private void HandleGrabbed(HandGrabInteractor interactor)
        {
            _isGrabbed = true;
            _bridge?.SetGrabActive(true);
        }

        private void HandleReleased(HandGrabInteractor interactor)
        {
            _isGrabbed = false;
            _bridge?.SetGrabActive(false);

            Vector2 local;
            if (_area == null || !_area.Contains(transform.position, out local))
            {
                // Событие WorkbenchChanged заставит WorkbenchItems перестроить
                // раскладку — этот GameObject будет уничтожен вместе с ней.
                _bridge?.RemoveFromWorkbench(_ingredient);
            }
        }
    }
}
