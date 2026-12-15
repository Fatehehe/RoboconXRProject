using UnityEngine;
using UnityEngine.XR.Hands;

namespace RoboconXR.Gameplay
{
    public readonly struct FallbackHandPoseSample
    {
        public readonly bool IsAvailable;
        public readonly Vector3 WristWorldPos;
        public readonly Quaternion WristWorldRot;
        public readonly Vector3 PalmWorldPos;
        public readonly Vector3 PalmNormalWorld;
        public readonly Vector3 FingersForwardWorld;
        public readonly float IndexCurl;
        public readonly float MiddleCurl;
        public readonly float RingCurl;
        public readonly float LittleCurl;
        public readonly float IndexPinch;

        public FallbackHandPoseSample(
            bool isAvailable,
            Vector3 wristWorldPos,
            Quaternion wristWorldRot,
            Vector3 palmWorldPos,
            Vector3 palmNormalWorld,
            Vector3 fingersForwardWorld,
            float indexCurl,
            float middleCurl,
            float ringCurl,
            float littleCurl,
            float indexPinch)
        {
            IsAvailable = isAvailable;
            WristWorldPos = wristWorldPos;
            WristWorldRot = wristWorldRot;
            PalmWorldPos = palmWorldPos;
            PalmNormalWorld = palmNormalWorld;
            FingersForwardWorld = fingersForwardWorld;
            IndexCurl = indexCurl;
            MiddleCurl = middleCurl;
            RingCurl = ringCurl;
            LittleCurl = littleCurl;
            IndexPinch = indexPinch;
        }
    }

    /// <summary>
    /// Scene Transform adapter used in Editor Play Mode when no live XRHandSubsystem is active.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class FallbackHandJointSource : MonoBehaviour
    {
        [SerializeField]
        [Tooltip("Optional right wrist Transform (e.g. R_Wrist). Auto-resolved by name if omitted.")]
        private Transform _rightWristTransform;

        [SerializeField]
        [Tooltip("Optional left wrist Transform (e.g. L_Wrist). Auto-resolved by name if omitted.")]
        private Transform _leftWristTransform;

        private struct FingerChain
        {
            public Transform Base;
            public Transform Proximal;
            public Transform Intermediate;
            public Transform Distal;
            public Transform Tip;
        }

        private sealed class HandCache
        {
            public Transform Wrist;
            public Transform Palm;
            public Transform ThumbTip;
            public FingerChain Index;
            public FingerChain Middle;
            public FingerChain Ring;
            public FingerChain Little;
            public bool Initialized;
        }

        private readonly HandCache _rightCache = new HandCache();
        private readonly HandCache _leftCache = new HandCache();

        private void Awake()
        {
            ResolveWristsIfMissing();
        }

        public bool TrySampleHand(Handedness handedness, out FallbackHandPoseSample sample)
        {
            if (handedness != Handedness.Left && handedness != Handedness.Right)
            {
                sample = default;
                return false;
            }

            ResolveWristsIfMissing();
            HandCache cache = handedness == Handedness.Left ? _leftCache : _rightCache;
            Transform wrist = handedness == Handedness.Left ? _leftWristTransform : _rightWristTransform;

            if (wrist == null || !wrist.gameObject.activeInHierarchy)
            {
                sample = default;
                return false;
            }

            EnsureJointCache(cache, wrist, handedness == Handedness.Left ? "L_" : "R_");

            Vector3 wristPos = wrist.position;
            Quaternion wristRot = wrist.rotation;
            Vector3 palmPos = cache.Palm != null ? cache.Palm.position : wristPos;
            Quaternion palmRot = cache.Palm != null ? cache.Palm.rotation : wristRot;

            Vector3 palmNormal = -(palmRot * Vector3.up).normalized;
            Vector3 fingersForward = (palmRot * Vector3.forward).normalized;

            float indexCurl = ComputeFingerCurl(cache.Index);
            float middleCurl = ComputeFingerCurl(cache.Middle);
            float ringCurl = ComputeFingerCurl(cache.Ring);
            float littleCurl = ComputeFingerCurl(cache.Little);

            float pinch01 = (cache.Index.Tip != null && cache.ThumbTip != null)
                ? Mathf.InverseLerp(0.075f, 0.022f, Vector3.Distance(cache.Index.Tip.position, cache.ThumbTip.position))
                : 0f;

            sample = new FallbackHandPoseSample(
                isAvailable: true,
                wristPos,
                wristRot,
                palmPos,
                palmNormal,
                fingersForward,
                indexCurl,
                middleCurl,
                ringCurl,
                littleCurl,
                pinch01);
            return true;
        }

        private void ResolveWristsIfMissing()
        {
            if (_rightWristTransform == null)
            {
                GameObject go = GameObject.Find("R_Wrist");
                if (go != null)
                    _rightWristTransform = go.transform;
            }

            if (_leftWristTransform == null)
            {
                GameObject go = GameObject.Find("L_Wrist");
                if (go != null)
                    _leftWristTransform = go.transform;
            }
        }

        private static void EnsureJointCache(HandCache cache, Transform wrist, string prefix)
        {
            if (cache.Initialized && cache.Wrist == wrist)
                return;

            cache.Wrist = wrist;
            cache.Palm = wrist.Find(prefix + "Palm");
            cache.Index = ResolveChain(wrist, prefix + "Index");
            cache.Middle = ResolveChain(wrist, prefix + "Middle");
            cache.Ring = ResolveChain(wrist, prefix + "Ring");
            cache.Little = ResolveChain(wrist, prefix + "Little");

            Transform thumbMeta = wrist.Find(prefix + "ThumbMetacarpal");
            Transform thumbProx = thumbMeta != null ? thumbMeta.Find(prefix + "ThumbProximal") : null;
            Transform thumbDist = thumbProx != null ? thumbProx.Find(prefix + "ThumbDistal") : null;
            cache.ThumbTip = thumbDist != null ? thumbDist.Find(prefix + "ThumbTip") : null;
            cache.Initialized = true;
        }

        private static FingerChain ResolveChain(Transform wrist, string prefix)
        {
            Transform meta = wrist.Find(prefix + "Metacarpal");
            Transform prox = meta != null ? meta.Find(prefix + "Proximal") : wrist.Find(prefix + "Proximal");
            Transform inter = prox != null ? prox.Find(prefix + "Intermediate") : null;
            Transform dist = inter != null ? inter.Find(prefix + "Distal") : null;
            Transform tip = dist != null ? dist.Find(prefix + "Tip") : null;

            return new FingerChain
            {
                Base = meta != null ? meta : wrist,
                Proximal = prox,
                Intermediate = inter,
                Distal = dist,
                Tip = tip
            };
        }

        private static float ComputeFingerCurl(in FingerChain chain)
        {
            if (chain.Base == null || chain.Proximal == null || chain.Intermediate == null || chain.Distal == null)
                return 0f;

            float flex1 = Mathf.Clamp(ComputeJointFlexDeg(chain.Base.rotation, chain.Proximal.rotation), 0f, 100f);
            float flex2 = Mathf.Clamp(ComputeJointFlexDeg(chain.Proximal.rotation, chain.Intermediate.rotation), 0f, 110f);
            float flex3 = Mathf.Clamp(ComputeJointFlexDeg(chain.Intermediate.rotation, chain.Distal.rotation), 0f, 95f);

            return Mathf.InverseLerp(25f, 225f, flex1 + flex2 + flex3);
        }

        private static float ComputeJointFlexDeg(Quaternion parentWorldRot, Quaternion childWorldRot)
        {
            Vector3 localDir = Quaternion.Inverse(parentWorldRot) * (childWorldRot * Vector3.forward);
            return Mathf.Atan2(-localDir.y, localDir.z) * Mathf.Rad2Deg;
        }
    }
}
