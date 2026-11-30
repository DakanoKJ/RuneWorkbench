using System.Collections.Generic;
using UnityEngine;

namespace RuneWorkbench.MR
{
    /// <summary>
    /// Отдаёт положение кончиков указательных пальцев и состояние щипка —
    /// единственное место, где остальной MR-код трогает трекинг рук.
    /// Остальные компоненты спрашивают позицию, а не лезут в скелет сами.
    /// </summary>
    public sealed class HandTips : MonoBehaviour
    {
        [SerializeField] private OVRHand leftHand;
        [SerializeField] private OVRHand rightHand;
        [SerializeField] private OVRSkeleton leftSkeleton;
        [SerializeField] private OVRSkeleton rightSkeleton;

        private readonly List<Transform> _indexTips = new List<Transform>(2);

#if UNITY_EDITOR
        private Transform _simulatedTip;
        private bool _isSimulatedPinching;
        private bool _simulatedRightHand = true;

        /// <summary>
        /// Позволяет Editor-симулятору задавать виртуальный кончик пальца и щипок мышью,
        /// когда шлем Meta Quest не подключён.
        /// </summary>
        public void SetSimulatedTip(Transform tipTransform, bool isPinching, bool isRightHand = true)
        {
            _simulatedTip = tipTransform;
            _isSimulatedPinching = isPinching;
            _simulatedRightHand = isRightHand;
        }
#endif

        /// <summary>Кончики указательных пальцев обеих отслеживаемых рук.</summary>
        public IReadOnlyList<Transform> IndexTips
        {
            get
            {
                _indexTips.Clear();
                AddTipIfTracked(leftHand, leftSkeleton);
                AddTipIfTracked(rightHand, rightSkeleton);
#if UNITY_EDITOR
                if (_indexTips.Count == 0 && _simulatedTip != null)
                {
                    _indexTips.Add(_simulatedTip);
                }
#endif
                return _indexTips;
            }
        }

        /// <summary>Щипок указательным и большим — им игрок размечает стол и чертит руну.</summary>
        public bool TryGetPinch(out Vector3 tipPosition)
        {
            return TryGetPinch(out tipPosition, out _);
        }

        /// <summary>Щипок с возвратом информации, какой именно рукой он совершён (правой или левой).</summary>
        public bool TryGetPinch(out Vector3 tipPosition, out bool isRightHand)
        {
#if UNITY_EDITOR
            if (_simulatedTip != null && _isSimulatedPinching)
            {
                tipPosition = _simulatedTip.position;
                isRightHand = _simulatedRightHand;
                return true;
            }
#endif
            bool hasRight = TryGetPinchFor(rightHand, rightSkeleton, out Vector3 rightTip, out float rightStrength);
            bool hasLeft = TryGetPinchFor(leftHand, leftSkeleton, out Vector3 leftTip, out float leftStrength);

            if (hasRight && hasLeft)
            {
                // Выбираем руку с более уверенным и сильным щипком
                if (rightStrength >= leftStrength)
                {
                    tipPosition = rightTip;
                    isRightHand = true;
                    return true;
                }

                tipPosition = leftTip;
                isRightHand = false;
                return true;
            }

            if (hasRight)
            {
                tipPosition = rightTip;
                isRightHand = true;
                return true;
            }

            if (hasLeft)
            {
                tipPosition = leftTip;
                isRightHand = false;
                return true;
            }

            tipPosition = Vector3.zero;
            isRightHand = false;
            return false;
        }

        /// <summary>Щипок конкретной руки: правой (right = true) или левой (right = false).</summary>
        public bool TryGetHandPinch(bool right, out Vector3 tipPosition)
        {
#if UNITY_EDITOR
            if (_simulatedTip != null && _isSimulatedPinching && _simulatedRightHand == right)
            {
                tipPosition = _simulatedTip.position;
                return true;
            }
#endif
            OVRHand hand = right ? rightHand : leftHand;
            OVRSkeleton skeleton = right ? rightSkeleton : leftSkeleton;
            return TryGetPinchFor(hand, skeleton, out tipPosition, out _);
        }

        private bool TryGetPinchFor(OVRHand hand, OVRSkeleton skeleton, out Vector3 tipPosition, out float pinchStrength)
        {
            tipPosition = Vector3.zero;
            pinchStrength = 0f;

            if (hand == null || !hand.IsTracked || !hand.GetFingerIsPinching(OVRHand.HandFinger.Index))
            {
                return false;
            }

            pinchStrength = hand.GetFingerPinchStrength(OVRHand.HandFinger.Index);
            if (pinchStrength < 0.25f)
            {
                return false;
            }

            Transform tip = FindIndexTip(skeleton);
            if (tip == null)
            {
                return false;
            }

            tipPosition = tip.position;
            if (tipPosition.sqrMagnitude < 0.001f)
            {
                return false;
            }

            return true;
        }

        private void AddTipIfTracked(OVRHand hand, OVRSkeleton skeleton)
        {
            if (hand == null || !hand.IsTracked)
            {
                return;
            }

            Transform tip = FindIndexTip(skeleton);
            if (tip != null)
            {
                _indexTips.Add(tip);
            }
        }

        /// <summary>
        /// Скелет наполняется не сразу после старта, поэтому кость ищется
        /// каждый раз, а не кэшируется в Awake.
        ///
        /// Номер кости зависит от версии скелета, а её выбирает не сцена, а
        /// глобальная настройка SDK. Номера у версий частично совпадают: в
        /// старом скелете 10 — средняя фаланга среднего пальца, в OpenXR —
        /// кончик указательного, поэтому искать «по любому из двух» нельзя.
        /// </summary>
        private static Transform FindIndexTip(OVRSkeleton skeleton)
        {
            if (skeleton == null || !skeleton.IsInitialized || !skeleton.IsDataValid)
            {
                return null;
            }

            OVRSkeleton.BoneId tipId = skeleton.GetSkeletonType().IsOpenXRHandSkeleton()
                ? OVRSkeleton.BoneId.XRHand_IndexTip
                : OVRSkeleton.BoneId.Hand_IndexTip;

            IList<OVRBone> bones = skeleton.Bones;
            if (bones == null)
            {
                return null;
            }

            for (int i = 0; i < bones.Count; i++)
            {
                if (bones[i].Id == tipId)
                {
                    return bones[i].Transform;
                }
            }

            return null;
        }
    }
}
