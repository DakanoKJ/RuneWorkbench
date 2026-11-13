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

        /// <summary>Кончики указательных пальцев обеих отслеживаемых рук.</summary>
        public IReadOnlyList<Transform> IndexTips
        {
            get
            {
                _indexTips.Clear();
                AddTipIfTracked(leftHand, leftSkeleton);
                AddTipIfTracked(rightHand, rightSkeleton);
                return _indexTips;
            }
        }

        /// <summary>Щипок указательным и большим — им игрок размечает стол и чертит руну.</summary>
        public bool TryGetPinch(out Vector3 tipPosition)
        {
            if (TryGetPinchFor(rightHand, rightSkeleton, out tipPosition))
            {
                return true;
            }

            return TryGetPinchFor(leftHand, leftSkeleton, out tipPosition);
        }

        private bool TryGetPinchFor(OVRHand hand, OVRSkeleton skeleton, out Vector3 tipPosition)
        {
            tipPosition = Vector3.zero;

            if (hand == null || !hand.IsTracked || !hand.GetFingerIsPinching(OVRHand.HandFinger.Index))
            {
                return false;
            }

            Transform tip = FindIndexTip(skeleton);
            if (tip == null)
            {
                return false;
            }

            tipPosition = tip.position;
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
