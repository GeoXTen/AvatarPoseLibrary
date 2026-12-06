using System;
using System.Collections.Generic;
using com.hhotatea.avatar_pose_library.model;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using VRC.Dynamics;
using VRC.SDK3.Avatars.Components;
using VRC.SDK3.Dynamics.Constraint.Components;
using VRC.SDK3.Dynamics.Contact.Components;
using VRC.SDKBase;

namespace com.hhotatea.avatar_pose_library.logic
{
    /// <summary>
    /// 途中参加プレイヤー（Late Joiner）にも Avatar Freeze のワールド座標・向きを再現する
    /// 12-bit ワールド原点同期システム（±512m、約 1cm 位置精度 / <0.25° Yaw 精度、PhysBone 0 本）。
    ///
    /// 【仕組み】
    /// ・Synced Parameters（計 12 bit、unsaved）:
    ///   - AnimPoseFreezeWSVal_{guid}   (Int  8 bit, 0..255) : 量子化座標 / 角度ペイロード
    ///   - AnimPoseFreezeWSCh0..2_{guid}(Bool 3 bit, 0..7)   : チャンネル番号
    ///   - AnimPoseFreezeWSValid_{guid} (Bool 1 bit)         : Prepare(0) / Commit(1) ストローブ
    /// ・8 チャンネル:
    ///   0: X Coarse (±512m), 1: X Fine (±2.5m),
    ///   2: Y Coarse (±512m), 3: Y Fine (±2.5m),
    ///   4: Z Coarse (±512m), 5: Z Fine (±2.5m),
    ///   6: Yaw Sin  (-1..1), 7: Yaw Cos (-1..1) -> VRCAimConstraint で 360° 連続復元
    /// ・Local（IsLocal == true）:
    ///   Cycle 1（約 5.8s）だけ 3 Proximity Receiver + 1 Sender で Anchor のワールド座標・Yaw を計測し、
    ///   Cache0..7（Int）へ保存すると同時に送信。Cycle 2 以降は Contact と計測制約を完全停止（0 CPU）し、
    ///   キャッシュ済み 8 チャンネルを約 5.6s 周期で継続ブロードキャストする。
    /// ・Remote（IsLocal == false）:
    ///   - 既存プレイヤー（Freeze 前に 3.0s 以上 Unfrozen を確認済み）は、従来のネイティブ
    ///     FreezeToWorld＋52 ボーン生ポーズスナップショットを 0F でそのまま維持。
    ///   - 途中参加プレイヤー（Late Joiner）は 8 チャンネルを受信完了した瞬間に
    ///     AnimPoseFreezeAnchor のソースを RemoteAnchor（場所 A）へ切り替え、場所 A へ正確に固定する。
    /// </summary>
    public static class FreezeLateJoinSyncBuilder
    {
        public const int ChannelCount = 8;

        public const float CoarseRange = 512f;
        public const float FineRange = 2.5f;
        public const float ReceiverOffset = 1.25f;
        public const float ReceiverRadius = 2.5f;
        public const float SenderRadius = 0.001f;

        // Sphere Proximity = 1 - (d - SenderRadius) / ReceiverRadius.
        // For normalized coordinate s in [-1, +1], d = ReceiverOffset - s in [0.25, 2.25].
        public const float ProxMin = 1f - (ReceiverOffset + 1f - SenderRadius) / ReceiverRadius; // 0.1004
        public const float ProxMax = 1f - (ReceiverOffset - 1f - SenderRadius) / ReceiverRadius; // 0.9004

        // VRChat VRCAvatarParameterDriver.Copy truncates Float -> Int.
        // Remapping [ProxMin, ProxMax] -> [0.5, 255.49] yields exact nearest-integer rounding in [0..255].
        public const float DestIntMin = 0.5f;
        public const float DestIntMax = 255.49f;

        public const float SettleDuration = 0.25f;
        public const float PrepDuration = 0.15f;
        public const float CommitDuration = 0.55f;
        public const float SpawnGraceDuration = 3.0f;

        // Modular Avatar FixedPrefab.prefab fallback GUID (only used if Resources/WorldOrigin.prefab is absent).
        const string ModularAvatarFixedPrefabGuid = "78828bfbcb4cb4ce3b00de044eb2d927";

        const string WorldOriginName = "WorldOrigin";
        const string Scale512Name = "Scale512";
        const string RotCopyName = "RotCopy";
        const string FwdPointName = "FwdPoint";
        const string CoarseXName = "CoarseX";
        const string CoarseYName = "CoarseY";
        const string CoarseZName = "CoarseZ";
        const string FineOffsetName = "FineOffset";
        const string FineXName = "FineX";
        const string FineYName = "FineY";
        const string FineZName = "FineZ";
        const string RemoteAnchorName = "RemoteAnchor";
        const string YawSinName = "YawSin";
        const string YawCosName = "YawCos";
        const string RemoteYawFollowerName = "RemoteYawFollower";
        const string RecvRootName = "RecvRoot";
        const string RecvXName = "RecvX";
        const string RecvYName = "RecvY";
        const string RecvZName = "RecvZ";
        const string ProbeXName = "ProbeX";
        const string ProbeYName = "ProbeY";
        const string ProbeZName = "ProbeZ";
        const string MeasureSenderName = "MeasureSender";

        static string RootPath => ConstVariables.AvatarFreezeWorldSyncRootName;
        static string WorldOriginPath => $"{RootPath}/{WorldOriginName}";
        static string Scale512Path => $"{WorldOriginPath}/{Scale512Name}";
        static string RotCopyPath => $"{WorldOriginPath}/{RotCopyName}";
        static string CoarseXPath => $"{WorldOriginPath}/{CoarseXName}";
        static string CoarseYPath => $"{CoarseXPath}/{CoarseYName}";
        static string CoarseZPath => $"{CoarseYPath}/{CoarseZName}";
        static string FineOffsetPath => $"{CoarseZPath}/{FineOffsetName}";
        static string FineXPath => $"{CoarseZPath}/{FineXName}";
        static string FineYPath => $"{FineXPath}/{FineYName}";
        static string FineZPath => $"{FineYPath}/{FineZName}";
        static string RemoteAnchorPath => $"{FineZPath}/{RemoteAnchorName}";
        static string YawSinPath => $"{WorldOriginPath}/{YawSinName}";
        static string YawCosPath => $"{YawSinPath}/{YawCosName}";
        static string RemoteYawFollowerPath => $"{WorldOriginPath}/{RemoteYawFollowerName}";
        static string RecvRootPath => $"{WorldOriginPath}/{RecvRootName}";
        static string RecvXPath => $"{RecvRootPath}/{RecvXName}";
        static string RecvYPath => $"{RecvRootPath}/{RecvYName}";
        static string RecvZPath => $"{RecvRootPath}/{RecvZName}";
        static string ProbeXPath => $"{RecvRootPath}/{ProbeXName}";
        static string ProbeYPath => $"{RecvRootPath}/{ProbeYName}";
        static string ProbeZPath => $"{RecvRootPath}/{ProbeZName}";
        static string MeasureSenderPath => $"{RecvRootPath}/{MeasureSenderName}";

        static readonly string[] DecodedSuffixes = { "XC", "XF", "YC", "YF", "ZC", "ZF", "YS", "YC2" };

        public static string ValParam(string guid) => $"{ConstVariables.AvatarFreezeWSValParamPrefix}_{guid}";
        public static string Ch0Param(string guid) => $"{ConstVariables.AvatarFreezeWSCh0ParamPrefix}_{guid}";
        public static string Ch1Param(string guid) => $"{ConstVariables.AvatarFreezeWSCh1ParamPrefix}_{guid}";
        public static string Ch2Param(string guid) => $"{ConstVariables.AvatarFreezeWSCh2ParamPrefix}_{guid}";
        public static string ValidParam(string guid) => $"{ConstVariables.AvatarFreezeWSValidParamPrefix}_{guid}";
        public static string AlwaysOneParam(string guid) => $"APLWS_One_{guid}";
        public static string SawUnfrozenParam(string guid) => $"APLWS_SawUnfrozen_{guid}";
        public static string ReadyParam(string guid) => $"APLWS_Ready_{guid}";
        public static string DecodedFloatParam(string guid, int ch) => $"APLWS_{DecodedSuffixes[ch]}_{guid}";
        public static string CacheIntParam(string guid, int ch) => $"APLWS_Cache{ch}_{guid}";
        public static string GotBoolParam(string guid, int ch) => $"APLWS_Got{ch}_{guid}";

        public static float DecodedFloatDefault(int ch) => ch == 7 ? 1f : 0.5f;

        static GameObject LoadWorldOriginPrefab()
        {
            var prefab = Resources.Load<GameObject>("WorldOrigin");
            if (prefab != null)
            {
                return prefab;
            }

            var maPath = AssetDatabase.GUIDToAssetPath(ModularAvatarFixedPrefabGuid);
            if (!string.IsNullOrEmpty(maPath))
            {
                prefab = AssetDatabase.LoadAssetAtPath<GameObject>(maPath);
                if (prefab != null)
                {
                    return prefab;
                }
            }

            Debug.LogWarning(
                "AvatarPoseLibrary: Could not load 'Resources/WorldOrigin.prefab' for Freeze Late-Joiner Sync.");
            return null;
        }

        public static Transform EnsureWorldSyncRig(Transform avatarRoot, Transform freezeAnchor)
        {
            if (avatarRoot == null || freezeAnchor == null)
            {
                return null;
            }

            var worldPrefab = LoadWorldOriginPrefab();
            if (worldPrefab == null)
            {
                return null;
            }

            DestroyWorldSyncRig(avatarRoot);

            var wsRoot = CreateChild(avatarRoot, ConstVariables.AvatarFreezeWorldSyncRootName);

            // 1. WorldOrigin: locked to global (0,0,0), rotation (0,0,0), scale (1,1,1)
            //    even when VRChat Avatar Scaling resizes the avatar.
            var worldOrigin = CreateChild(wsRoot, WorldOriginName);
            var woPc = worldOrigin.gameObject.AddComponent<VRCParentConstraint>();
            woPc.Sources.Add(new VRCConstraintSource(worldPrefab.transform, 1f, Vector3.zero, Vector3.zero));
            woPc.PositionAtRest = Vector3.zero;
            woPc.RotationAtRest = Vector3.zero;
            woPc.GlobalWeight = 1f;
            woPc.Locked = true;
            woPc.IsActive = false;

            var woSc = worldOrigin.gameObject.AddComponent<VRCScaleConstraint>();
            woSc.Sources.Add(new VRCConstraintSource(worldPrefab.transform, 1f, Vector3.zero, Vector3.zero));
            woSc.ScaleAtRest = Vector3.one;
            woSc.GlobalWeight = 1f;
            woSc.Locked = true;
            woSc.IsActive = false;

            // 2. Scale512: worldPos = Lerp(WorldOrigin, FreezeAnchor, 1/512) = Anchor / 512.
            var scale512 = CreateChild(worldOrigin, Scale512Name);
            var s512 = scale512.gameObject.AddComponent<VRCPositionConstraint>();
            s512.Sources.Add(new VRCConstraintSource(freezeAnchor, 1f, Vector3.zero, Vector3.zero));
            s512.PositionAtRest = Vector3.zero;
            s512.SolveInLocalSpace = false;
            s512.GlobalWeight = 1f / CoarseRange;
            s512.Locked = true;
            s512.IsActive = false;

            // 3. RotCopy (Y-only) + FwdPoint: worldPos = (sin(yaw), 0, cos(yaw)).
            var rotCopy = CreateChild(worldOrigin, RotCopyName);
            var rc = rotCopy.gameObject.AddComponent<VRCRotationConstraint>();
            rc.Sources.Add(new VRCConstraintSource(freezeAnchor, 1f, Vector3.zero, Vector3.zero));
            rc.AffectsRotationX = false;
            rc.AffectsRotationY = true;
            rc.AffectsRotationZ = false;
            rc.RotationAtRest = Vector3.zero;
            rc.GlobalWeight = 1f;
            rc.Locked = true;
            rc.IsActive = false;

            var fwdPoint = CreateChild(rotCopy, FwdPointName);
            fwdPoint.localPosition = new Vector3(0f, 0f, 1f);

            // 4. Reconstructed Coarse hierarchy (disjoint 1-axis child transforms).
            var coarseX = CreateChild(worldOrigin, CoarseXName);
            var coarseY = CreateChild(coarseX, CoarseYName);
            var coarseZ = CreateChild(coarseY, CoarseZName);

            // 5. FineOffset under CoarseZ: worldPos = CoarseZ + (Anchor - CoarseZ) / 2.5.
            var fineOffset = CreateChild(coarseZ, FineOffsetName);
            var foPc = fineOffset.gameObject.AddComponent<VRCPositionConstraint>();
            foPc.Sources.Add(new VRCConstraintSource(freezeAnchor, 1f, Vector3.zero, Vector3.zero));
            foPc.PositionAtRest = Vector3.zero;
            foPc.SolveInLocalSpace = false;
            foPc.GlobalWeight = 1f / FineRange;
            foPc.Locked = true;
            foPc.IsActive = false;

            // 6. Reconstructed Fine hierarchy + RemoteYawFollower + RemoteAnchor.
            var fineX = CreateChild(coarseZ, FineXName);
            var fineY = CreateChild(fineX, FineYName);
            var fineZ = CreateChild(fineY, FineZName);

            var yawSin = CreateChild(worldOrigin, YawSinName);
            var yawCos = CreateChild(yawSin, YawCosName);
            yawCos.localPosition = new Vector3(0f, 0f, 1f);

            var yawFollower = CreateChild(worldOrigin, RemoteYawFollowerName);
            var aim = yawFollower.gameObject.AddComponent<VRCAimConstraint>();
            aim.Sources.Add(new VRCConstraintSource(yawCos, 1f, Vector3.zero, Vector3.zero));
            aim.AimAxis = Vector3.forward;
            aim.UpAxis = Vector3.up;
            aim.WorldUp = VRCConstraintBase.WorldUpType.SceneUp;
            aim.AffectsRotationX = false;
            aim.AffectsRotationY = true;
            aim.AffectsRotationZ = false;
            aim.RotationAtRest = Vector3.zero;
            aim.GlobalWeight = 1f;
            aim.Locked = true;
            aim.IsActive = false;

            var remoteAnchor = CreateChild(fineZ, RemoteAnchorName);
            var raRc = remoteAnchor.gameObject.AddComponent<VRCRotationConstraint>();
            raRc.Sources.Add(new VRCConstraintSource(yawFollower, 1f, Vector3.zero, Vector3.zero));
            raRc.RotationAtRest = Vector3.zero;
            raRc.GlobalWeight = 1f;
            raRc.Locked = true;
            raRc.IsActive = false;

            // 7. RecvRoot + 3 Proximity VRCContactReceivers + 1 VRCContactSender.
            var recvRoot = CreateChild(worldOrigin, RecvRootName);
            var rrPc = recvRoot.gameObject.AddComponent<VRCPositionConstraint>();
            rrPc.Sources.Add(new VRCConstraintSource(worldOrigin, 1f, Vector3.zero, Vector3.zero));
            rrPc.Sources.Add(new VRCConstraintSource(coarseZ, 0f, Vector3.zero, Vector3.zero));
            rrPc.PositionAtRest = Vector3.zero;
            rrPc.SolveInLocalSpace = false;
            rrPc.GlobalWeight = 1f;
            rrPc.Locked = true;
            rrPc.IsActive = false;

            CreateProximityReceiver(recvRoot, RecvXName, new Vector3(ReceiverOffset, 0f, 0f), ConstVariables.AvatarFreezeWSProxXParam);
            CreateProximityReceiver(recvRoot, RecvYName, new Vector3(0f, ReceiverOffset, 0f), ConstVariables.AvatarFreezeWSProxYParam);
            CreateProximityReceiver(recvRoot, RecvZName, new Vector3(0f, 0f, ReceiverOffset), ConstVariables.AvatarFreezeWSProxZParam);

            // Dedicated 1-axis isolation probes under RecvRoot:
            // Each probe ONLY ever writes its own single axis, so its other two local axes remain permanently 0.000
            // (immune to AAO stripping constant 0 curves on MeasureSender).
            var probeX = CreateAxisProbe(recvRoot, ProbeXName, scale512, fineOffset, fwdPoint, true, false, false);
            var probeY = CreateAxisProbe(recvRoot, ProbeYName, scale512, fineOffset, fwdPoint, false, true, false);
            var probeZ = CreateAxisProbe(recvRoot, ProbeZName, scale512, fineOffset, fwdPoint, false, false, true);

            // MeasureSender writes ALL 3 axes every frame from whichever 1-axis probe is active!
            var senderObj = CreateChild(recvRoot, MeasureSenderName);
            var msPc = senderObj.gameObject.AddComponent<VRCPositionConstraint>();
            msPc.Sources.Add(new VRCConstraintSource(probeX, 1f, Vector3.zero, Vector3.zero));
            msPc.Sources.Add(new VRCConstraintSource(probeY, 0f, Vector3.zero, Vector3.zero));
            msPc.Sources.Add(new VRCConstraintSource(probeZ, 0f, Vector3.zero, Vector3.zero));
            msPc.PositionAtRest = Vector3.zero;
            msPc.SolveInLocalSpace = false;
            msPc.AffectsPositionX = true;
            msPc.AffectsPositionY = true;
            msPc.AffectsPositionZ = true;
            msPc.GlobalWeight = 1f;
            msPc.Locked = true;
            msPc.IsActive = false;

            var sender = senderObj.gameObject.AddComponent<VRCContactSender>();
            sender.shapeType = ContactBase.ShapeType.Sphere;
            sender.radius = SenderRadius;
            sender.collisionTags = new List<string> { ConstVariables.AvatarFreezeWSContactTag };
            sender.enabled = false;

            return remoteAnchor;
        }

        static Transform CreateAxisProbe(
            Transform parent,
            string name,
            Transform scale512,
            Transform fineOffset,
            Transform fwdPoint,
            bool ax,
            bool ay,
            bool az)
        {
            var probe = CreateChild(parent, name);
            var pc = probe.gameObject.AddComponent<VRCPositionConstraint>();
            pc.Sources.Add(new VRCConstraintSource(scale512, 1f, Vector3.zero, Vector3.zero));
            pc.Sources.Add(new VRCConstraintSource(fineOffset, 0f, Vector3.zero, Vector3.zero));
            pc.Sources.Add(new VRCConstraintSource(fwdPoint, 0f, Vector3.zero, Vector3.zero));
            pc.PositionAtRest = Vector3.zero;
            pc.SolveInLocalSpace = false;
            pc.AffectsPositionX = ax;
            pc.AffectsPositionY = ay;
            pc.AffectsPositionZ = az;
            pc.GlobalWeight = 1f;
            pc.Locked = true;
            pc.IsActive = false;
            return probe;
        }

        static void CreateProximityReceiver(Transform parent, string name, Vector3 localPos, string parameterName)
        {
            var child = CreateChild(parent, name);
            child.localPosition = localPos;
            var recv = child.gameObject.AddComponent<VRCContactReceiver>();
            recv.shapeType = ContactBase.ShapeType.Sphere;
            recv.radius = ReceiverRadius;
            recv.receiverType = ContactReceiver.ReceiverType.Proximity;
            recv.parameter = parameterName;
            recv.collisionTags = new List<string> { ConstVariables.AvatarFreezeWSContactTag };
            recv.allowSelf = true;
            recv.allowOthers = false;
            recv.localOnly = true;
            recv.enabled = false;
        }

        public static bool IsWorldSyncRigValid(
            Transform avatarRoot,
            Transform freezeAnchor,
            out Transform remoteAnchor,
            out string reason)
        {
            remoteAnchor = null;
            if (avatarRoot == null || freezeAnchor == null)
            {
                reason = "Missing avatar root or freeze anchor.";
                return false;
            }

            var wsRoot = avatarRoot.Find(ConstVariables.AvatarFreezeWorldSyncRootName);
            if (wsRoot == null)
            {
                reason = $"Missing '{ConstVariables.AvatarFreezeWorldSyncRootName}' for Freeze Late-Joiner Sync.";
                return false;
            }

            remoteAnchor = avatarRoot.Find(RemoteAnchorPath);
            if (remoteAnchor == null || remoteAnchor.GetComponent<VRCRotationConstraint>() == null)
            {
                reason = "Freeze Late-Joiner Sync rig is missing RemoteAnchor.";
                return false;
            }

            if (avatarRoot.Find(WorldOriginPath)?.GetComponent<VRCParentConstraint>() == null ||
                avatarRoot.Find(WorldOriginPath)?.GetComponent<VRCScaleConstraint>() == null ||
                avatarRoot.Find(RecvXPath)?.GetComponent<VRCContactReceiver>() == null ||
                avatarRoot.Find(RecvYPath)?.GetComponent<VRCContactReceiver>() == null ||
                avatarRoot.Find(RecvZPath)?.GetComponent<VRCContactReceiver>() == null ||
                avatarRoot.Find(MeasureSenderPath)?.GetComponent<VRCContactSender>() == null)
            {
                reason = "Freeze Late-Joiner Sync rig is incomplete.";
                return false;
            }

            var anchorPc = freezeAnchor.GetComponent<VRCParentConstraint>();
            if (anchorPc == null || anchorPc.Sources.Count < 2 || anchorPc.Sources[1].SourceTransform != remoteAnchor)
            {
                reason = "Freeze anchor does not reference RemoteAnchor as Source 1.";
                return false;
            }

            reason = null;
            return true;
        }

        public static void DestroyWorldSyncRig(Transform avatarRoot)
        {
            if (avatarRoot == null)
            {
                return;
            }

            var existing = avatarRoot.Find(ConstVariables.AvatarFreezeWorldSyncRootName);
            if (existing != null)
            {
                UnityEngine.Object.DestroyImmediate(existing.gameObject);
            }
        }

        public static void AddWorldSyncParameters(AnimatorController controller, string guid)
        {
            AddParamIfMissing(controller, "IsLocal", AnimatorControllerParameterType.Bool, defaultBool: true);

            // Synced (12 bits)
            AddParamIfMissing(controller, ValParam(guid), AnimatorControllerParameterType.Int, defaultInt: 0);
            AddParamIfMissing(controller, Ch0Param(guid), AnimatorControllerParameterType.Bool, defaultBool: false);
            AddParamIfMissing(controller, Ch1Param(guid), AnimatorControllerParameterType.Bool, defaultBool: false);
            AddParamIfMissing(controller, Ch2Param(guid), AnimatorControllerParameterType.Bool, defaultBool: false);
            AddParamIfMissing(controller, ValidParam(guid), AnimatorControllerParameterType.Bool, defaultBool: false);

            // Local-only contact outputs & helpers
            AddParamIfMissing(controller, ConstVariables.AvatarFreezeWSProxXParam, AnimatorControllerParameterType.Float, defaultFloat: 0f);
            AddParamIfMissing(controller, ConstVariables.AvatarFreezeWSProxYParam, AnimatorControllerParameterType.Float, defaultFloat: 0f);
            AddParamIfMissing(controller, ConstVariables.AvatarFreezeWSProxZParam, AnimatorControllerParameterType.Float, defaultFloat: 0f);

            AddParamIfMissing(controller, AlwaysOneParam(guid), AnimatorControllerParameterType.Float, defaultFloat: 1f);
            AddParamIfMissing(controller, SawUnfrozenParam(guid), AnimatorControllerParameterType.Bool, defaultBool: false);
            AddParamIfMissing(controller, ReadyParam(guid), AnimatorControllerParameterType.Bool, defaultBool: false);

            for (var ch = 0; ch < ChannelCount; ch++)
            {
                AddParamIfMissing(controller, DecodedFloatParam(guid, ch), AnimatorControllerParameterType.Float, defaultFloat: DecodedFloatDefault(ch));
                AddParamIfMissing(controller, CacheIntParam(guid, ch), AnimatorControllerParameterType.Int, defaultInt: 0);
                AddParamIfMissing(controller, GotBoolParam(guid, ch), AnimatorControllerParameterType.Bool, defaultBool: false);
            }
        }

        /// <summary>
        /// AnimPoseFreezeRig の各クリップへ WorldOrigin / RemoteYawFollower / RemoteAnchor の
        /// IsActive カーブと AnimPoseFreezeAnchor の Source0/Source1 ウェイトを追加します。
        /// </summary>
        public static void AddAnchorAndWorldOriginCurves(
            AnimationClip clip,
            bool useRemoteAnchor,
            bool worldOriginActive,
            bool remoteYawActive,
            float duration)
        {
            var anchorPath = ConstVariables.AvatarFreezeAnchorName;
            SetConstant(clip, anchorPath, typeof(VRCParentConstraint), "Sources.source0.Weight", useRemoteAnchor ? 0f : 1f, duration);
            SetConstant(clip, anchorPath, typeof(VRCParentConstraint), "Sources.source1.Weight", useRemoteAnchor ? 1f : 0f, duration);

            var woActiveVal = worldOriginActive ? 1f : 0f;
            SetConstant(clip, WorldOriginPath, typeof(VRCParentConstraint), "m_Enabled", 1f, duration);
            SetConstant(clip, WorldOriginPath, typeof(VRCParentConstraint), "IsActive", woActiveVal, duration);
            SetConstant(clip, WorldOriginPath, typeof(VRCScaleConstraint), "m_Enabled", 1f, duration);
            SetConstant(clip, WorldOriginPath, typeof(VRCScaleConstraint), "IsActive", woActiveVal, duration);

            var ryActiveVal = remoteYawActive ? 1f : 0f;
            SetConstant(clip, RemoteYawFollowerPath, typeof(VRCAimConstraint), "m_Enabled", 1f, duration);
            SetConstant(clip, RemoteYawFollowerPath, typeof(VRCAimConstraint), "IsActive", ryActiveVal, duration);
            SetIdentityRotation(clip, RemoteYawFollowerPath, duration);

            SetConstant(clip, RemoteAnchorPath, typeof(VRCRotationConstraint), "m_Enabled", 1f, duration);
            SetConstant(clip, RemoteAnchorPath, typeof(VRCRotationConstraint), "IsActive", ryActiveVal, duration);
        }

        public static void AddWorldSyncLayers(AnimatorController controller, AvatarPoseData poseLibrary)
        {
            AddApplyBlendTreeLayer(controller, poseLibrary);
            AddRoleClassifierLayer(controller, poseLibrary);
            AddLocalTransmitterLayer(controller, poseLibrary);
            AddRemoteReceiverLayer(controller, poseLibrary);
        }

        /// <summary>
        /// Layer 1: Direct BlendTree driving CoarseX/Y/Z, FineX/Y/Z, and YawSin/YawCos
        /// from decoded floats (0..1). Shared cleanly by Local (CoarseZ for Fine measurement)
        /// and Remote (RemoteAnchor reconstruction).
        /// </summary>
        static void AddApplyBlendTreeLayer(AnimatorController controller, AvatarPoseData poseLibrary)
        {
            var guid = poseLibrary.Guid;
            var layerName = $"{ConstVariables.AvatarFreezeWSLayerPrefix}_Apply_{guid}";
            var alwaysOne = AlwaysOneParam(guid);

            var layer = new AnimatorControllerLayer
            {
                name = layerName,
                defaultWeight = 1f,
                stateMachine = new AnimatorStateMachine(),
                blendingMode = AnimatorLayerBlendingMode.Override,
            };
            controller.AddLayer(layer);
            var actual = controller.layers[controller.layers.Length - 1];

            var state = actual.stateMachine.AddState("ApplyWorldCoords");
            state.writeDefaultValues = false;
            actual.stateMachine.defaultState = state;

            var directTree = new BlendTree
            {
                name = layerName,
                blendType = BlendTreeType.Direct,
                useAutomaticThresholds = false,
            };
            state.motion = directTree;

            var axes = new (int ch, string path, string axis, float range)[]
            {
                (0, CoarseXPath, "x", CoarseRange),
                (1, FineXPath, "x", FineRange),
                (2, CoarseYPath, "y", CoarseRange),
                (3, FineYPath, "y", FineRange),
                (4, CoarseZPath, "z", CoarseRange),
                (5, FineZPath, "z", FineRange),
                (6, YawSinPath, "x", 1f),
                (7, YawCosPath, "z", 1f),
            };

            foreach (var entry in axes)
            {
                var sub = new BlendTree
                {
                    name = $"WS_{DecodedSuffixes[entry.ch]}",
                    blendType = BlendTreeType.Simple1D,
                    blendParameter = DecodedFloatParam(guid, entry.ch),
                    useAutomaticThresholds = false,
                };
                sub.AddChild(BuildSingleAxisPosClip($"WS_{DecodedSuffixes[entry.ch]}_Min", entry.path, entry.axis, -entry.range), 0f);
                sub.AddChild(BuildSingleAxisPosClip($"WS_{DecodedSuffixes[entry.ch]}_Max", entry.path, entry.axis, entry.range), 1f);
                directTree.AddChild(sub);
            }

            var children = directTree.children;
            for (var i = 0; i < children.Length; i++)
            {
                children[i].directBlendParameter = alwaysOne;
            }
            directTree.children = children;
        }

        /// <summary>
        /// Layer 2: Distinguishes LocalOwner, ExistingPlayer (>= 3.0s unfrozen seen),
        /// and LateJoiner (spawned with Freeze ON or flipped ON during 3.0s grace window).
        /// </summary>
        static void AddRoleClassifierLayer(AnimatorController controller, AvatarPoseData poseLibrary)
        {
            var guid = poseLibrary.Guid;
            var freezeParam = $"{ConstVariables.AvatarFreezeParamPrefix}_{guid}";
            var sawUnfrozen = SawUnfrozenParam(guid);
            var readyParam = ReadyParam(guid);

            var layer = new AnimatorControllerLayer
            {
                name = $"{ConstVariables.AvatarFreezeWSLayerPrefix}_Role_{guid}",
                defaultWeight = 0f,
                stateMachine = new AnimatorStateMachine(),
                blendingMode = AnimatorLayerBlendingMode.Override,
            };
            controller.AddLayer(layer);
            var actual = controller.layers[controller.layers.Length - 1];

            var initState = actual.stateMachine.AddState("Init");
            initState.writeDefaultValues = false;
            initState.motion = BuildEmptyClip("WS_Role_Init", 1f / 60f);
            actual.stateMachine.defaultState = initState;

            var localOwner = actual.stateMachine.AddState("LocalOwner");
            localOwner.writeDefaultValues = false;
            localOwner.motion = BuildEmptyClip("WS_Role_Local", 1f / 60f);
            {
                var drv = localOwner.AddSafeParameterDriver();
                drv.localOnly = true;
                drv.parameters.Add(SetBoolParam(sawUnfrozen, true));
                drv.parameters.Add(SetBoolParam(readyParam, false));
            }

            var spawnGrace = actual.stateMachine.AddState("SpawnGrace");
            spawnGrace.writeDefaultValues = false;
            spawnGrace.motion = BuildEmptyClip("WS_Role_Grace", SpawnGraceDuration);

            var existingPlayer = actual.stateMachine.AddState("ExistingPlayer");
            existingPlayer.writeDefaultValues = false;
            existingPlayer.motion = BuildEmptyClip("WS_Role_Existing", 1f / 60f);
            {
                var drv = existingPlayer.AddSafeParameterDriver();
                drv.localOnly = false;
                drv.parameters.Add(SetBoolParam(sawUnfrozen, true));
                drv.parameters.Add(SetBoolParam(readyParam, false));
            }

            var lateJoinWait = actual.stateMachine.AddState("LateJoinWait");
            lateJoinWait.writeDefaultValues = false;
            lateJoinWait.motion = BuildEmptyClip("WS_Role_LateWait", 1f / 60f);

            var lateJoinReady = actual.stateMachine.AddState("LateJoinReady");
            lateJoinReady.writeDefaultValues = false;
            lateJoinReady.motion = BuildEmptyClip("WS_Role_LateReady", 1f / 60f);
            {
                var drv = lateJoinReady.AddSafeParameterDriver();
                drv.localOnly = false;
                drv.parameters.Add(SetBoolParam(readyParam, true));
            }

            var remoteReset = actual.stateMachine.AddState("RemoteReset");
            remoteReset.writeDefaultValues = false;
            remoteReset.motion = BuildEmptyClip("WS_Role_Reset", 1f / 60f);
            {
                var drv = remoteReset.AddSafeParameterDriver();
                drv.localOnly = false;
                drv.parameters.Add(SetBoolParam(readyParam, false));
                drv.parameters.Add(SetBoolParam(sawUnfrozen, true));
                for (var ch = 0; ch < ChannelCount; ch++)
                {
                    drv.parameters.Add(SetBoolParam(GotBoolParam(guid, ch), false));
                }
            }

            // Init transitions
            var initToLocal = initState.MakeTransition(localOwner, false);
            initToLocal.conditions = new[] { CondBool("IsLocal", true) };

            var initToLate = initState.MakeTransition(lateJoinWait, false);
            initToLate.conditions = new[] { CondBool("IsLocal", false), CondBool(freezeParam, true) };

            var initToGrace = initState.MakeTransition(spawnGrace, false);
            initToGrace.conditions = new[] { CondBool("IsLocal", false), CondBool(freezeParam, false) };

            // SpawnGrace transitions
            var graceToLate = spawnGrace.MakeTransition(lateJoinWait, false);
            graceToLate.conditions = new[] { CondBool(freezeParam, true) };

            var graceToExisting = spawnGrace.MakeTransition(existingPlayer, true);
            graceToExisting.exitTime = 1f;
            graceToExisting.conditions = new[] { CondBool(freezeParam, false) };

            // LateJoinWait transitions
            var waitCancel = lateJoinWait.MakeTransition(remoteReset, false);
            waitCancel.conditions = new[] { CondBool(freezeParam, false) };

            var waitAllGot = lateJoinWait.MakeTransition(lateJoinReady, false);
            var gotConds = new List<AnimatorCondition> { CondBool(freezeParam, true) };
            for (var ch = 0; ch < ChannelCount; ch++)
            {
                gotConds.Add(CondBool(GotBoolParam(guid, ch), true));
            }
            waitAllGot.conditions = gotConds.ToArray();

            // LateJoinReady -> RemoteReset on unfreeze
            var readyCancel = lateJoinReady.MakeTransition(remoteReset, false);
            readyCancel.conditions = new[] { CondBool(freezeParam, false) };

            // RemoteReset -> ExistingPlayer
            var resetDone = remoteReset.MakeTransition(existingPlayer, true);
            resetDone.exitTime = 1f;
        }

        enum ProbeMode
        {
            Disabled,
            CoarseX,
            FineX,
            CoarseY,
            FineY,
            CoarseZ,
            FineZ,
            YawSin,
            YawCos,
        }

        /// <summary>
        /// Layer 3: Local-only (IsLocal == true) pipelined measurer (Cycle 1) and
        /// zero-contact continuous broadcaster (Cycle 2+).
        /// </summary>
        static void AddLocalTransmitterLayer(AnimatorController controller, AvatarPoseData poseLibrary)
        {
            var guid = poseLibrary.Guid;
            var freezeParam = $"{ConstVariables.AvatarFreezeParamPrefix}_{guid}";
            var valParam = ValParam(guid);
            var ch0 = Ch0Param(guid);
            var ch1 = Ch1Param(guid);
            var ch2 = Ch2Param(guid);
            var validParam = ValidParam(guid);

            var layer = new AnimatorControllerLayer
            {
                name = $"{ConstVariables.AvatarFreezeWSLayerPrefix}_Tx_{guid}",
                defaultWeight = 1f,
                stateMachine = new AnimatorStateMachine(),
                blendingMode = AnimatorLayerBlendingMode.Override,
            };
            controller.AddLayer(layer);
            var actual = controller.layers[controller.layers.Length - 1];

            var disabledPrepClip = BuildProbeClip(ProbeMode.Disabled, PrepDuration);
            var disabledCommitClip = BuildProbeClip(ProbeMode.Disabled, CommitDuration);
            var disabledIdleClip = BuildProbeClip(ProbeMode.Disabled, 1f / 60f);

            var idleState = actual.stateMachine.AddState("Idle");
            idleState.writeDefaultValues = false;
            idleState.motion = disabledIdleClip;
            actual.stateMachine.defaultState = idleState;
            {
                var drv = idleState.AddSafeParameterDriver();
                drv.localOnly = true;
                drv.parameters.Add(SetBoolParam(validParam, false));
            }

            var settleState = actual.stateMachine.AddState("Settle");
            settleState.writeDefaultValues = false;
            settleState.motion = BuildProbeClip(ProbeMode.CoarseX, SettleDuration);
            {
                var drv = settleState.AddSafeParameterDriver();
                drv.localOnly = true;
                drv.parameters.Add(SetBoolParam(validParam, false));
                drv.parameters.Add(SetBoolParam(ch0, false));
                drv.parameters.Add(SetBoolParam(ch1, false));
                drv.parameters.Add(SetBoolParam(ch2, false));
            }

            var enter = idleState.MakeTransition(settleState, false);
            enter.conditions = new[] { CondBool("IsLocal", true), CondBool(freezeParam, true) };

            var settleCancel = settleState.MakeTransition(idleState, false);
            settleCancel.conditions = new[] { CondBool(freezeParam, false) };

            // Channel table:
            //   ch: probe while prepping, probe pre-positioned during commit for next channel,
            //       proximity param to sample, coarse float to update in commit (or null).
            var channels = new (
                int ch,
                ProbeMode currentProbe,
                ProbeMode nextProbe,
                string proxParam,
                string coarseDecodedParam)[]
            {
                (0, ProbeMode.CoarseX, ProbeMode.FineX, ConstVariables.AvatarFreezeWSProxXParam, DecodedFloatParam(guid, 0)),
                (1, ProbeMode.FineX, ProbeMode.CoarseY, ConstVariables.AvatarFreezeWSProxXParam, null),
                (2, ProbeMode.CoarseY, ProbeMode.FineY, ConstVariables.AvatarFreezeWSProxYParam, DecodedFloatParam(guid, 2)),
                (3, ProbeMode.FineY, ProbeMode.CoarseZ, ConstVariables.AvatarFreezeWSProxYParam, null),
                (4, ProbeMode.CoarseZ, ProbeMode.FineZ, ConstVariables.AvatarFreezeWSProxZParam, DecodedFloatParam(guid, 4)),
                (5, ProbeMode.FineZ, ProbeMode.YawSin, ConstVariables.AvatarFreezeWSProxZParam, null),
                (6, ProbeMode.YawSin, ProbeMode.YawCos, ConstVariables.AvatarFreezeWSProxXParam, null),
                (7, ProbeMode.YawCos, ProbeMode.Disabled, ConstVariables.AvatarFreezeWSProxZParam, null),
            };

            // Cycle 1: Measure & transmit all 8 channels
            var measPreps = new AnimatorState[ChannelCount];
            var measCommits = new AnimatorState[ChannelCount];
            for (var i = 0; i < ChannelCount; i++)
            {
                var c = channels[i];
                var cacheParam = CacheIntParam(guid, c.ch);

                var prep = actual.stateMachine.AddState($"Meas_{c.ch}_Prep");
                prep.writeDefaultValues = false;
                prep.motion = BuildProbeClip(c.currentProbe, PrepDuration);
                {
                    var drv = prep.AddSafeParameterDriver();
                    drv.localOnly = true;
                    // Sample contact proximity independently into both Cache and synced Val (no intra-driver RAW dependency).
                    drv.parameters.Add(CopyRangeParam(c.proxParam, cacheParam, ProxMin, ProxMax, DestIntMin, DestIntMax));
                    drv.parameters.Add(CopyRangeParam(c.proxParam, valParam, ProxMin, ProxMax, DestIntMin, DestIntMax));
                    drv.parameters.Add(SetBoolParam(ch0, (c.ch & 1) != 0));
                    drv.parameters.Add(SetBoolParam(ch1, (c.ch & 2) != 0));
                    drv.parameters.Add(SetBoolParam(ch2, (c.ch & 4) != 0));
                    drv.parameters.Add(SetBoolParam(validParam, false));
                }

                var commit = actual.stateMachine.AddState($"Meas_{c.ch}_Commit");
                commit.writeDefaultValues = false;
                commit.motion = c.nextProbe == ProbeMode.Disabled
                    ? disabledCommitClip
                    : BuildProbeClip(c.nextProbe, CommitDuration);
                {
                    var drv = commit.AddSafeParameterDriver();
                    drv.localOnly = true;
                    if (!string.IsNullOrEmpty(c.coarseDecodedParam))
                    {
                        // Move CoarseX/Y/Z to the exact quantized integer coordinate so FineOffset
                        // measures the exact residual during this 0.55s Commit window!
                        drv.parameters.Add(CopyRangeParam(cacheParam, c.coarseDecodedParam, 0f, 255f, 0f, 1f));
                    }
                    drv.parameters.Add(SetBoolParam(validParam, true));
                }

                var prepCancel = prep.MakeTransition(idleState, false);
                prepCancel.conditions = new[] { CondBool(freezeParam, false) };
                var prepNext = prep.MakeTransition(commit, true);
                prepNext.exitTime = 1f;

                var commitCancel = commit.MakeTransition(idleState, false);
                commitCancel.conditions = new[] { CondBool(freezeParam, false) };

                measPreps[i] = prep;
                measCommits[i] = commit;
            }

            var settleDone = settleState.MakeTransition(measPreps[0], true);
            settleDone.exitTime = 1f;
            for (var i = 0; i < ChannelCount - 1; i++)
            {
                var next = measCommits[i].MakeTransition(measPreps[i + 1], true);
                next.exitTime = 1f;
            }

            // Cycle 2+: Zero-contact continuous broadcast loop from cached ints
            var txPreps = new AnimatorState[ChannelCount];
            var txCommits = new AnimatorState[ChannelCount];
            for (var ch = 0; ch < ChannelCount; ch++)
            {
                var cacheParam = CacheIntParam(guid, ch);

                var prep = actual.stateMachine.AddState($"Tx_{ch}_Prep");
                prep.writeDefaultValues = false;
                prep.motion = disabledPrepClip;
                {
                    var drv = prep.AddSafeParameterDriver();
                    drv.localOnly = true;
                    drv.parameters.Add(CopyDirectParam(cacheParam, valParam));
                    drv.parameters.Add(SetBoolParam(ch0, (ch & 1) != 0));
                    drv.parameters.Add(SetBoolParam(ch1, (ch & 2) != 0));
                    drv.parameters.Add(SetBoolParam(ch2, (ch & 4) != 0));
                    drv.parameters.Add(SetBoolParam(validParam, false));
                }

                var commit = actual.stateMachine.AddState($"Tx_{ch}_Commit");
                commit.writeDefaultValues = false;
                commit.motion = disabledCommitClip;
                {
                    var drv = commit.AddSafeParameterDriver();
                    drv.localOnly = true;
                    drv.parameters.Add(SetBoolParam(validParam, true));
                }

                var prepCancel = prep.MakeTransition(idleState, false);
                prepCancel.conditions = new[] { CondBool(freezeParam, false) };
                var prepNext = prep.MakeTransition(commit, true);
                prepNext.exitTime = 1f;

                var commitCancel = commit.MakeTransition(idleState, false);
                commitCancel.conditions = new[] { CondBool(freezeParam, false) };

                txPreps[ch] = prep;
                txCommits[ch] = commit;
            }

            var cycle1To2 = measCommits[ChannelCount - 1].MakeTransition(txPreps[0], true);
            cycle1To2.exitTime = 1f;

            for (var ch = 0; ch < ChannelCount; ch++)
            {
                var next = txCommits[ch].MakeTransition(txPreps[(ch + 1) % ChannelCount], true);
                next.exitTime = 1f;
            }
        }

        /// <summary>
        /// Layer 4: Remote-only Late-Joiner packet decoder. Latches each channel (0..7)
        /// once when Valid == true and Got{ch} == false, mapping synced Int [0..255] -> Float [0..1].
        /// </summary>
        static void AddRemoteReceiverLayer(AnimatorController controller, AvatarPoseData poseLibrary)
        {
            var guid = poseLibrary.Guid;
            var freezeParam = $"{ConstVariables.AvatarFreezeParamPrefix}_{guid}";
            var valParam = ValParam(guid);
            var ch0 = Ch0Param(guid);
            var ch1 = Ch1Param(guid);
            var ch2 = Ch2Param(guid);
            var validParam = ValidParam(guid);
            var sawUnfrozen = SawUnfrozenParam(guid);

            var layer = new AnimatorControllerLayer
            {
                name = $"{ConstVariables.AvatarFreezeWSLayerPrefix}_Rx_{guid}",
                defaultWeight = 0f,
                stateMachine = new AnimatorStateMachine(),
                blendingMode = AnimatorLayerBlendingMode.Override,
            };
            controller.AddLayer(layer);
            var actual = controller.layers[controller.layers.Length - 1];

            var frameClip = BuildEmptyClip("WS_Rx_Frame", 1f / 60f);

            var rxIdle = actual.stateMachine.AddState("Rx_Idle");
            rxIdle.writeDefaultValues = false;
            rxIdle.motion = frameClip;
            actual.stateMachine.defaultState = rxIdle;

            for (var ch = 0; ch < ChannelCount; ch++)
            {
                var gotParam = GotBoolParam(guid, ch);
                var decodedParam = DecodedFloatParam(guid, ch);

                var latch = actual.stateMachine.AddState($"Rx_Latch_{ch}");
                latch.writeDefaultValues = false;
                latch.motion = frameClip;
                {
                    var drv = latch.AddSafeParameterDriver();
                    drv.localOnly = false;
                    drv.parameters.Add(CopyRangeParam(valParam, decodedParam, 0f, 255f, 0f, 1f));
                    drv.parameters.Add(SetBoolParam(gotParam, true));
                }

                var toLatch = rxIdle.MakeTransition(latch, false);
                toLatch.conditions = new[]
                {
                    CondBool("IsLocal", false),
                    CondBool(freezeParam, true),
                    CondBool(sawUnfrozen, false),
                    CondBool(validParam, true),
                    CondBool(ch0, (ch & 1) != 0),
                    CondBool(ch1, (ch & 2) != 0),
                    CondBool(ch2, (ch & 4) != 0),
                    CondBool(gotParam, false),
                };

                var back = latch.MakeTransition(rxIdle, true);
                back.exitTime = 1f;
            }
        }

        static AnimationClip BuildProbeClip(ProbeMode mode, float duration)
        {
            var clip = new AnimationClip
            {
                name = $"AnimPoseFreezeWS_Probe_{mode}_{duration:0.##}",
                frameRate = 60f,
                legacy = false,
            };

            bool active = mode != ProbeMode.Disabled;
            bool useCoarseOrigin = mode == ProbeMode.FineX || mode == ProbeMode.FineY || mode == ProbeMode.FineZ;
            int srcIdx = useCoarseOrigin
                ? 1
                : (mode == ProbeMode.YawSin || mode == ProbeMode.YawCos ? 2 : 0);
            bool ax = mode == ProbeMode.CoarseX || mode == ProbeMode.FineX || mode == ProbeMode.YawSin;
            bool ay = mode == ProbeMode.CoarseY || mode == ProbeMode.FineY;
            bool az = mode == ProbeMode.CoarseZ || mode == ProbeMode.FineZ || mode == ProbeMode.YawCos;

            float activeVal = active ? 1f : 0f;

            // Scale512, RotCopy, FineOffset
            SetConstant(clip, Scale512Path, typeof(VRCPositionConstraint), "m_Enabled", 1f, duration);
            SetConstant(clip, Scale512Path, typeof(VRCPositionConstraint), "IsActive", activeVal, duration);

            SetConstant(clip, RotCopyPath, typeof(VRCRotationConstraint), "m_Enabled", 1f, duration);
            SetConstant(clip, RotCopyPath, typeof(VRCRotationConstraint), "IsActive", activeVal, duration);
            SetIdentityRotation(clip, RotCopyPath, duration);

            SetConstant(clip, FineOffsetPath, typeof(VRCPositionConstraint), "m_Enabled", 1f, duration);
            SetConstant(clip, FineOffsetPath, typeof(VRCPositionConstraint), "IsActive", activeVal, duration);

            // RecvRoot: Source0 = WorldOrigin, Source1 = CoarseZ
            SetConstant(clip, RecvRootPath, typeof(VRCPositionConstraint), "m_Enabled", 1f, duration);
            SetConstant(clip, RecvRootPath, typeof(VRCPositionConstraint), "IsActive", activeVal, duration);
            SetConstant(clip, RecvRootPath, typeof(VRCPositionConstraint), "Sources.source0.Weight", useCoarseOrigin ? 0f : 1f, duration);
            SetConstant(clip, RecvRootPath, typeof(VRCPositionConstraint), "Sources.source1.Weight", useCoarseOrigin ? 1f : 0f, duration);

            // Dedicated 1-axis probes (only active axis runs; unselected axes stay permanently at local 0)
            SetAxisProbeCurves(clip, ProbeXPath, active && ax, srcIdx, duration);
            SetAxisProbeCurves(clip, ProbeYPath, active && ay, srcIdx, duration);
            SetAxisProbeCurves(clip, ProbeZPath, active && az, srcIdx, duration);

            // MeasureSender: ALL 3 axes always written from the active 1-axis probe (Source0=ProbeX, Source1=ProbeY, Source2=ProbeZ)
            SetConstant(clip, MeasureSenderPath, typeof(VRCPositionConstraint), "m_Enabled", 1f, duration);
            SetConstant(clip, MeasureSenderPath, typeof(VRCPositionConstraint), "IsActive", activeVal, duration);
            SetConstant(clip, MeasureSenderPath, typeof(VRCPositionConstraint), "Sources.source0.Weight", ax ? 1f : 0f, duration);
            SetConstant(clip, MeasureSenderPath, typeof(VRCPositionConstraint), "Sources.source1.Weight", ay ? 1f : 0f, duration);
            SetConstant(clip, MeasureSenderPath, typeof(VRCPositionConstraint), "Sources.source2.Weight", az ? 1f : 0f, duration);

            // 3 Receivers + 1 Sender enabled ONLY during Cycle 1 measurement (0 contact CPU otherwise).
            SetConstant(clip, RecvXPath, typeof(VRCContactReceiver), "m_Enabled", activeVal, duration);
            SetConstant(clip, RecvYPath, typeof(VRCContactReceiver), "m_Enabled", activeVal, duration);
            SetConstant(clip, RecvZPath, typeof(VRCContactReceiver), "m_Enabled", activeVal, duration);
            SetConstant(clip, MeasureSenderPath, typeof(VRCContactSender), "m_Enabled", activeVal, duration);

            return clip;
        }

        static void SetAxisProbeCurves(AnimationClip clip, string path, bool isActive, int srcIdx, float duration)
        {
            SetConstant(clip, path, typeof(VRCPositionConstraint), "m_Enabled", 1f, duration);
            SetConstant(clip, path, typeof(VRCPositionConstraint), "IsActive", isActive ? 1f : 0f, duration);
            SetConstant(clip, path, typeof(VRCPositionConstraint), "Sources.source0.Weight", srcIdx == 0 ? 1f : 0f, duration);
            SetConstant(clip, path, typeof(VRCPositionConstraint), "Sources.source1.Weight", srcIdx == 1 ? 1f : 0f, duration);
            SetConstant(clip, path, typeof(VRCPositionConstraint), "Sources.source2.Weight", srcIdx == 2 ? 1f : 0f, duration);
        }

        static AnimationClip BuildSingleAxisPosClip(string name, string path, string axis, float value)
        {
            var clip = new AnimationClip
            {
                name = name,
                frameRate = 60f,
                legacy = false,
            };
            SetConstant(clip, path, typeof(Transform), "m_LocalPosition.x", axis == "x" ? value : 0f, 1f / 60f);
            SetConstant(clip, path, typeof(Transform), "m_LocalPosition.y", axis == "y" ? value : 0f, 1f / 60f);
            SetConstant(clip, path, typeof(Transform), "m_LocalPosition.z", axis == "z" ? value : 0f, 1f / 60f);
            return clip;
        }

        static AnimationClip BuildEmptyClip(string name, float duration)
        {
            var clip = new AnimationClip
            {
                name = name,
                frameRate = 60f,
                legacy = false,
            };
            // Tiny dummy curve on the root so Unity preserves exact clip duration for timed exitTime = 1 transitions.
            SetConstant(clip, RootPath, typeof(Transform), "m_LocalScale.x", 1f, duration);
            return clip;
        }

        static void SetIdentityRotation(AnimationClip clip, string path, float duration)
        {
            SetConstant(clip, path, typeof(Transform), "m_LocalRotation.x", 0f, duration);
            SetConstant(clip, path, typeof(Transform), "m_LocalRotation.y", 0f, duration);
            SetConstant(clip, path, typeof(Transform), "m_LocalRotation.z", 0f, duration);
            SetConstant(clip, path, typeof(Transform), "m_LocalRotation.w", 1f, duration);
        }

        static void SetConstant(AnimationClip clip, string path, Type type, string property, float value, float duration)
        {
            clip.SetCurve(path, type, property, AnimationCurve.Constant(0f, duration, value));
        }

        static Transform CreateChild(Transform parent, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = Vector3.one;
            return go.transform;
        }

        static AnimatorCondition CondBool(string param, bool expected)
        {
            return new AnimatorCondition
            {
                mode = expected ? AnimatorConditionMode.If : AnimatorConditionMode.IfNot,
                parameter = param,
            };
        }

        static VRC_AvatarParameterDriver.Parameter SetBoolParam(string name, bool value)
        {
            return new VRC_AvatarParameterDriver.Parameter
            {
                type = VRC_AvatarParameterDriver.ChangeType.Set,
                name = name,
                value = value ? 1f : 0f,
            };
        }

        static VRC_AvatarParameterDriver.Parameter CopyDirectParam(string source, string dest)
        {
            return new VRC_AvatarParameterDriver.Parameter
            {
                type = VRC_AvatarParameterDriver.ChangeType.Copy,
                source = source,
                name = dest,
                convertRange = false,
            };
        }

        static VRC_AvatarParameterDriver.Parameter CopyRangeParam(
            string source,
            string dest,
            float sourceMin,
            float sourceMax,
            float destMin,
            float destMax)
        {
            return new VRC_AvatarParameterDriver.Parameter
            {
                type = VRC_AvatarParameterDriver.ChangeType.Copy,
                source = source,
                name = dest,
                convertRange = true,
                sourceMin = sourceMin,
                sourceMax = sourceMax,
                destMin = destMin,
                destMax = destMax,
            };
        }

        static void AddParamIfMissing(
            AnimatorController controller,
            string name,
            AnimatorControllerParameterType type,
            float defaultFloat = 0f,
            int defaultInt = 0,
            bool defaultBool = false)
        {
            foreach (var p in controller.parameters)
            {
                if (p.name == name)
                {
                    return;
                }
            }

            controller.AddParameter(new AnimatorControllerParameter
            {
                name = name,
                type = type,
                defaultFloat = defaultFloat,
                defaultInt = defaultInt,
                defaultBool = defaultBool,
            });
        }
    }
}
