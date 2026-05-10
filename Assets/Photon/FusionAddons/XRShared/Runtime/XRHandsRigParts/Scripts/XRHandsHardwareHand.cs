using Fusion.XR.Shared.Base;
using UnityEngine;
using System.Collections.Generic;
using Fusion.XR.Shared.Core;
using System;
#if XRHANDS_AVAILABLE
using UnityEngine.XR.Hands;
#endif
#if XRHANDS_SYNCHRONIZATION_ADDON_AVAILABLE
using Fusion.Addons.XRHandsSync;
#endif

namespace Fusion.XR.Shared.XRHands
{
    /// <summary>
    /// Rig part to represent hand tracking, backed by Unity's XRHand. 
    /// If XRHands is not installed, the rigpart will be disabled
    /// </summary>
#if XRHANDS_AVAILABLE && XRHANDS_SYNCHRONIZATION_ADDON_AVAILABLE
    public class XRHandsHardwareHand : HardwareHand, IGrabbingProvider, ISkeletonDriverLogicOverride
    {
        [Header("Pinch detection")]
        [SerializeField] bool updateIsPinching = true;
        [SerializeField] float pinchThreshold = 0.02f;
        [SerializeField] bool usePinchForGrabbing = true;

        [Header("Fist grabbing detection")]
        [SerializeField] float fistFingerToPalmThreshold = 0.06f;
        [SerializeField] int minCurledFingersForGrab = 3;

        [Header("XRHands specific bones configuration (if used with Meta rig's OVRSkeleton, ...)")]
        public Transform handBonesRootOverride = null;
        public bool dontUpdateBonesTransforms = false;

        #region ISkeletonDriverLogicOverride
        public Transform SkeletonDriverRootOverride => handBonesRootOverride;
        public bool DontUpdateBonesTransforms => dontUpdateBonesTransforms;
        #endregion

#if XRHANDS_SYNCHRONIZATION_ADDON_AVAILABLE
        public override Pose WorldIndexTipPose => collectableSkeletonDriver.WorldIndexTipPose;
        public override Pose WorldWristPose => collectableSkeletonDriver.WorldWristPose;
#endif
        public bool IsPinching { get; set; } = false;
        public bool IsGrabbingGesture { get; set; } = false;

        #region IGrabbingProvider
        public bool IsGrabbing => (usePinchForGrabbing && IsPinching) || IsGrabbingGesture;
        #endregion

#if XRHANDS_SYNCHRONIZATION_ADDON_AVAILABLE
        protected XRHandCollectableSkeletonDriver collectableSkeletonDriver;
        public override Pose RigPartPose
        {
            get
            {
                if (Rig != null && collectableSkeletonDriver != null)
                {
                    return collectableSkeletonDriver.WorldWristPose;
                }

                return base.RigPartPose;
            }
        }


        protected override void RegisterToHardwareRig()
        {
            if (collectableSkeletonDriver == null && Side != RigPartSide.Undefined)
            {
                var leftHand = Side == RigPartSide.Left ? true : false;
                collectableSkeletonDriver = XRHandCollectableSkeletonDriverHelper.SetupXRHandsboneCollector(gameObject, leftHand: leftHand);
            }
            base.RegisterToHardwareRig();
        }
#endif

        #region Tracking status
#if XRHANDS_SYNCHRONIZATION_ADDON_AVAILABLE
#if XRHANDS_AVAILABLE
        XRHandSubsystem handSubsystem;
        bool noHandSubsystemErrorDisplayed = false;
        protected virtual void DetectHandSubsystems()
        {
            if (handSubsystem != null) return;

            var handSubsystems = new List<XRHandSubsystem>();
            SubsystemManager.GetSubsystems(handSubsystems);
            for (var i = 0; i < handSubsystems.Count; ++i)
            {
                var availableHandSubsystem = handSubsystems[i];
                if (availableHandSubsystem.running)
                {
                    handSubsystem = availableHandSubsystem;
                    handSubsystem.updatedHands += UpdatedHands;
                    break;
                }
            }
            if (handSubsystems.Count == 0 && noHandSubsystemErrorDisplayed == false)
            {
                noHandSubsystemErrorDisplayed = true;
                Debug.LogError("No hand subsystem: hand tracking won't work");
            }
        }


        protected override void OnDestroy()
        {
            base.OnDestroy();
            if (handSubsystem != null)
            {
                handSubsystem.updatedHands -= UpdatedHands;
            }
        }

        private void UpdatedHands(XRHandSubsystem subsystem, XRHandSubsystem.UpdateSuccessFlags flags, XRHandSubsystem.UpdateType type)
        {
            IsPinching = false;
            IsGrabbingGesture = false;

            var thumbTipAvailable = collectableSkeletonDriver.TryGetBoneRigRelativePose(XRHandJointID.ThumbTip, out var thumbTipPose);
            var indexTipAvailable = collectableSkeletonDriver.TryGetBoneRigRelativePose(XRHandJointID.IndexTip, out var indexTipPose);

            if (updateIsPinching && indexTipAvailable && thumbTipAvailable)
            {
                var indexDistance = Vector3.Distance(indexTipPose.position, thumbTipPose.position);
                if (indexDistance < pinchThreshold)
                {
                    IsPinching = true;
                }
            }

            // Fist grab: at least N curled fingers (tips close to palm/wrist reference).
            var palmAvailable = collectableSkeletonDriver.TryGetBoneRigRelativePose(XRHandJointID.Palm, out var palmPose);
            if (palmAvailable == false)
            {
                palmAvailable = collectableSkeletonDriver.TryGetBoneRigRelativePose(XRHandJointID.Wrist, out palmPose);
            }

            if (palmAvailable)
            {
                var middleTipAvailable = collectableSkeletonDriver.TryGetBoneRigRelativePose(XRHandJointID.MiddleTip, out var middleTipPose);
                var ringTipAvailable = collectableSkeletonDriver.TryGetBoneRigRelativePose(XRHandJointID.RingTip, out var ringTipPose);
                var littleTipAvailable = collectableSkeletonDriver.TryGetBoneRigRelativePose(XRHandJointID.LittleTip, out var littleTipPose);

                int curledFingers = 0;

                if (indexTipAvailable && Vector3.Distance(indexTipPose.position, palmPose.position) < fistFingerToPalmThreshold)
                {
                    curledFingers++;
                }
                if (middleTipAvailable && Vector3.Distance(middleTipPose.position, palmPose.position) < fistFingerToPalmThreshold)
                {
                    curledFingers++;
                }
                if (ringTipAvailable && Vector3.Distance(ringTipPose.position, palmPose.position) < fistFingerToPalmThreshold)
                {
                    curledFingers++;
                }
                if (littleTipAvailable && Vector3.Distance(littleTipPose.position, palmPose.position) < fistFingerToPalmThreshold)
                {
                    curledFingers++;
                }

                IsGrabbingGesture = curledFingers >= Mathf.Clamp(minCurledFingersForGrab, 1, 4);
            }
        }
#endif
#endif

        public override void DoUpdateTrackingStatus()
        {
            base.DoUpdateTrackingStatus();
            TrackingStatus = RigPartTrackingstatus.NotTracked;
#if XRHANDS_SYNCHRONIZATION_ADDON_AVAILABLE
#if XRHANDS_AVAILABLE
            DetectHandSubsystems();
            if (handSubsystem == null) return;
            var hand = Side == Core.RigPartSide.Left ? handSubsystem.leftHand : handSubsystem.rightHand;
            if (hand.isTracked)
            {
                TrackingStatus = RigPartTrackingstatus.Tracked;
            }
            else
            {
                IsPinching = false;
                IsGrabbingGesture = false;
            }
#endif
#endif
        }
        #endregion

        private void OnValidate()
        {
#if !XRHANDS_AVAILABLE
            Debug.LogError("[XRHandsHardwareHand] Unity XR Hands package is required for finger tracking");
#endif
        }
    }
#else
    public class XRHandsHardwareHand : HardwareHand {}
#endif
}
