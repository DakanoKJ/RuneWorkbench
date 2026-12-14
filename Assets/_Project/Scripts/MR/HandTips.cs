using System.Collections.Generic;
using UnityEngine;

namespace RuneWorkbench.MR
{
    /// <summary>
    /// Отдаёт положение кончиков пальцев, щипка и естественного захвата кистью (pinch + fist) —
    /// единственное место, где MR-код обращается к трекингу рук.
    /// Кости скелета кэшируются один раз после инициализации OVRSkeleton, без линейного поиска каждый кадр.
    /// </summary>
    public sealed class HandTips : MonoBehaviour
    {
        private struct CachedHandBones
        {
            public bool Valid;
            public Transform IndexTip;
            public Transform ThumbTip;
            public Transform MiddleTip;
            public Transform RingTip;
            public Transform Palm;
        }

        [SerializeField] private OVRHand leftHand;
        [SerializeField] private OVRHand rightHand;
        [SerializeField] private OVRSkeleton leftSkeleton;
        [SerializeField] private OVRSkeleton rightSkeleton;

        private readonly List<Transform> _indexTips = new List<Transform>(2);
        private CachedHandBones _leftBones;
        private CachedHandBones _rightBones;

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
                AddTipIfTracked(leftHand, leftSkeleton, ref _leftBones);
                AddTipIfTracked(rightHand, rightSkeleton, ref _rightBones);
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
            bool hasRight = TryGetPinchFor(rightHand, rightSkeleton, ref _rightBones, out Vector3 rightTip, out float rightStrength, out _);
            bool hasLeft = TryGetPinchFor(leftHand, leftSkeleton, ref _leftBones, out Vector3 leftTip, out float leftStrength, out _);

            if (hasRight && hasLeft)
            {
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
            return TryGetHandPinch(right, out tipPosition, out _);
        }

        /// <summary>Щипок конкретной руки с ориентацией кисти.</summary>
        public bool TryGetHandPinch(bool right, out Vector3 tipPosition, out Quaternion handRotation)
        {
#if UNITY_EDITOR
            if (_simulatedTip != null && _isSimulatedPinching && _simulatedRightHand == right)
            {
                tipPosition = _simulatedTip.position;
                handRotation = _simulatedTip.rotation;
                return true;
            }
#endif
            if (right)
            {
                if (TryGetPinchFor(rightHand, rightSkeleton, ref _rightBones, out tipPosition, out _, out handRotation))
                {
                    return true;
                }
            }
            else
            {
                if (TryGetPinchFor(leftHand, leftSkeleton, ref _leftBones, out tipPosition, out _, out handRotation))
                {
                    return true;
                }
            }

            handRotation = Quaternion.identity;
            return false;
        }

        /// <summary>
        /// Естественный захват предмета рукой: поддерживает как точный щипок (указательным/средним),
        /// так и захват всей ладонью/кулаком. Гистерезис (isHolding = true) снижает порог отпускания,
        /// чтобы предмет не выскальзывал из руки при быстром замахе и броске.
        /// </summary>
        public bool TryGetHandGrab(bool right, out Vector3 grabPosition, out Quaternion handRotation, bool isHolding = false)
        {
#if UNITY_EDITOR
            if (_simulatedTip != null && _isSimulatedPinching && _simulatedRightHand == right)
            {
                grabPosition = _simulatedTip.position;
                handRotation = _simulatedTip.rotation;
                return true;
            }
#endif
            OVRHand hand = right ? rightHand : leftHand;
            OVRSkeleton skeleton = right ? rightSkeleton : leftSkeleton;
            if (right)
            {
                return TryGetGrabFor(hand, skeleton, ref _rightBones, isHolding, out grabPosition, out handRotation);
            }

            return TryGetGrabFor(hand, skeleton, ref _leftBones, isHolding, out grabPosition, out handRotation);
        }

        /// <summary>Находится ли рука (кончик пальца или ладонь) рядом с точкой — для hover-отклика.</summary>
        public bool IsAnyHandNear(Vector3 worldPoint, float radius)
        {
            IReadOnlyList<Transform> tips = IndexTips;
            float rSqr = radius * radius;
            for (int i = 0; i < tips.Count; i++)
            {
                Transform tip = tips[i];
                if (tip != null && (tip.position - worldPoint).sqrMagnitude <= rSqr)
                {
                    return true;
                }
            }

            if (rightHand != null && rightHand.IsTracked && _rightBones.Valid && _rightBones.Palm != null &&
                (_rightBones.Palm.position - worldPoint).sqrMagnitude <= rSqr * 1.35f)
            {
                return true;
            }

            if (leftHand != null && leftHand.IsTracked && _leftBones.Valid && _leftBones.Palm != null &&
                (_leftBones.Palm.position - worldPoint).sqrMagnitude <= rSqr * 1.35f)
            {
                return true;
            }

            return false;
        }

        /// <summary>
        /// Нативное системное событие меню приложения Meta Quest: левая ладонь к себе с иконкой (≡)
        /// и короткий щипок указательным и большим пальцами (или кнопка Start/Menu на левом контроллере).
        /// </summary>
        public bool WasLeftHandMenuTriggered()
        {
            return OVRInput.GetDown(OVRInput.Button.Start);
        }

        /// <summary>
        /// Запасной детектор жеста меню левой руки: срабатывает только когда прошивка Quest
        /// распознала SystemGesture (левая ладонь поднята к лицу с иконкой ≡) и игрок делает
        /// щипок указательным или средним пальцем.
        /// </summary>
        public bool IsLeftHandMenuGesture(Transform head)
        {
            if (leftHand == null || !leftHand.IsTracked || !leftHand.IsSystemGestureInProgress)
            {
                return false;
            }

            bool indexPinch = leftHand.GetFingerIsPinching(OVRHand.HandFinger.Index) &&
                              leftHand.GetFingerPinchStrength(OVRHand.HandFinger.Index) >= 0.45f;
            bool middlePinch = leftHand.GetFingerIsPinching(OVRHand.HandFinger.Middle) &&
                               leftHand.GetFingerPinchStrength(OVRHand.HandFinger.Middle) >= 0.50f;
            return indexPinch || middlePinch;
        }

        private bool TryGetGrabFor(OVRHand hand, OVRSkeleton skeleton, ref CachedHandBones bones, bool isHolding,
            out Vector3 grabPosition, out Quaternion handRotation)
        {
            grabPosition = Vector3.zero;
            handRotation = Quaternion.identity;

            if (hand == null || !hand.IsTracked)
            {
                return false;
            }

            EnsureBonesCached(skeleton, ref bones);
            if (!bones.Valid || bones.IndexTip == null)
            {
                return false;
            }

            float indexStrength = hand.GetFingerPinchStrength(OVRHand.HandFinger.Index);
            float middleStrength = hand.GetFingerPinchStrength(OVRHand.HandFinger.Middle);
            float pinchThreshold = isHolding ? 0.14f : 0.34f;

            bool indexPinch = hand.GetFingerIsPinching(OVRHand.HandFinger.Index) || indexStrength >= pinchThreshold;
            bool middlePinch = hand.GetFingerIsPinching(OVRHand.HandFinger.Middle) || middleStrength >= (pinchThreshold + 0.06f);

            if (indexPinch || middlePinch)
            {
                Vector3 pos = bones.ThumbTip != null
                    ? Vector3.Lerp(bones.IndexTip.position, bones.ThumbTip.position, 0.45f)
                    : bones.IndexTip.position;

                if (pos.sqrMagnitude < 0.001f)
                {
                    return false;
                }

                grabPosition = pos;
                handRotation = hand.transform.rotation;
                return true;
            }

            // Естественный захват ладонью/кулаком: средний и безымянный пальцы согнуты к центру ладони.
            if (bones.Palm != null && bones.MiddleTip != null && bones.RingTip != null)
            {
                Vector3 palmPos = bones.Palm.position;
                float curlThreshold = isHolding ? 0.092f : 0.072f;
                float curlSqr = curlThreshold * curlThreshold;

                bool middleCurled = (bones.MiddleTip.position - palmPos).sqrMagnitude <= curlSqr;
                bool ringCurled = (bones.RingTip.position - palmPos).sqrMagnitude <= curlSqr;
                bool indexCurled = (bones.IndexTip.position - palmPos).sqrMagnitude <= (curlThreshold + 0.015f) * (curlThreshold + 0.015f);

                if (middleCurled && ringCurled && indexCurled && palmPos.sqrMagnitude >= 0.001f)
                {
                    grabPosition = palmPos;
                    handRotation = hand.transform.rotation;
                    return true;
                }
            }

            return false;
        }

        private bool TryGetPinchFor(OVRHand hand, OVRSkeleton skeleton, ref CachedHandBones bones,
            out Vector3 tipPosition, out float pinchStrength, out Quaternion handRotation)
        {
            tipPosition = Vector3.zero;
            pinchStrength = 0f;
            handRotation = Quaternion.identity;

            if (hand == null || !hand.IsTracked || !hand.GetFingerIsPinching(OVRHand.HandFinger.Index))
            {
                return false;
            }

            pinchStrength = hand.GetFingerPinchStrength(OVRHand.HandFinger.Index);
            if (pinchStrength < 0.25f)
            {
                return false;
            }

            EnsureBonesCached(skeleton, ref bones);
            if (!bones.Valid || bones.IndexTip == null)
            {
                return false;
            }

            tipPosition = bones.IndexTip.position;
            handRotation = hand.transform.rotation;
            return tipPosition.sqrMagnitude >= 0.001f;
        }

        private void AddTipIfTracked(OVRHand hand, OVRSkeleton skeleton, ref CachedHandBones bones)
        {
            if (hand == null || !hand.IsTracked)
            {
                return;
            }

            EnsureBonesCached(skeleton, ref bones);
            if (bones.Valid && bones.IndexTip != null)
            {
                _indexTips.Add(bones.IndexTip);
            }
        }

        private static void EnsureBonesCached(OVRSkeleton skeleton, ref CachedHandBones bones)
        {
            if (bones.Valid && bones.IndexTip != null)
            {
                return;
            }

            if (skeleton == null || !skeleton.IsInitialized || !skeleton.IsDataValid)
            {
                return;
            }

            IList<OVRBone> list = skeleton.Bones;
            if (list == null || list.Count == 0)
            {
                return;
            }

            bool openXr = skeleton.GetSkeletonType().IsOpenXRHandSkeleton();
            OVRSkeleton.BoneId indexId = openXr ? OVRSkeleton.BoneId.XRHand_IndexTip : OVRSkeleton.BoneId.Hand_IndexTip;
            OVRSkeleton.BoneId thumbId = openXr ? OVRSkeleton.BoneId.XRHand_ThumbTip : OVRSkeleton.BoneId.Hand_ThumbTip;
            OVRSkeleton.BoneId middleId = openXr ? OVRSkeleton.BoneId.XRHand_MiddleTip : OVRSkeleton.BoneId.Hand_MiddleTip;
            OVRSkeleton.BoneId ringId = openXr ? OVRSkeleton.BoneId.XRHand_RingTip : OVRSkeleton.BoneId.Hand_RingTip;
            OVRSkeleton.BoneId palmId = openXr ? OVRSkeleton.BoneId.XRHand_Palm : OVRSkeleton.BoneId.Hand_Middle1;

            for (int i = 0; i < list.Count; i++)
            {
                OVRBone bone = list[i];
                if (bone.Id == indexId) bones.IndexTip = bone.Transform;
                else if (bone.Id == thumbId) bones.ThumbTip = bone.Transform;
                else if (bone.Id == middleId) bones.MiddleTip = bone.Transform;
                else if (bone.Id == ringId) bones.RingTip = bone.Transform;
                else if (bone.Id == palmId) bones.Palm = bone.Transform;
            }

            bones.Valid = bones.IndexTip != null;
        }
    }
}
