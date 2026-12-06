using System;
using System.Collections.Generic;
using UnityEditor.Animations;
using UnityEngine;
using VRC.Dynamics;
using VRC.SDK3.Dynamics.Constraint.Components;
using com.hhotatea.avatar_pose_library.editor;
using com.hhotatea.avatar_pose_library.model;

namespace com.hhotatea.avatar_pose_library.logic
{
    /// <summary>
    /// ポーズを焼き込まずに体全体を回転させる仕組み。
    ///
    /// 【従来の方式】
    /// MotionBuilder.BuildBodyRotation がクリップの RootQ（Hips の回転）へ
    /// 「回転 * RootQ」を焼き込んだ複製を作っていました。
    /// 軸ごとの段数の組み合わせ分だけクリップが増えるため、
    /// 1ポーズあたり Steps^3 * 4 本（Steps=3 で 108 本）必要でした。
    ///
    /// 【この方式】
    /// アバタールート直下に「回すだけの」Transform の鎖を作り、
    /// アーマチュア側は RotationConstraint / PositionConstraint で追従させます。
    ///
    /// 【なぜ Unity の制約なのか】
    /// Unity の RotationConstraint / PositionConstraint は Unity 自身が評価するため、
    /// エディターおよび Play モードで傾きをそのまま確認できます。
    /// アップロード時は VRChat SDK（AvatarDynamicsSetup の SubstituteConstraint）が
    /// Unity の制約を VRChat の制約へ自動変換し、対象コンポーネントを指す
    /// アニメーションのバインディングも合わせて付け替えます。
    /// このリグが動かしているのは AnimPoseBodyRotateRig 以下の Transform なので、
    /// そのパスは変換の影響を受けません。
    ///
    ///   AvatarRoot
    ///   ├─ Armature                ... 位置も親子関係も変えない（制約で追従するだけ）
    ///   │  └─ Hips
    ///   └─ AnimPoseBodyRotateRig   ... 回転の支点（Hips の位置）に置く
    ///      └─ Height (localPosition.y)  ... 高さスライダー。回転の外側に置く
    ///         └─ Y   (localRotation.y)
    ///            └─ X   (localRotation.x)
    ///               └─ Z   (localRotation.z)
    ///
    /// 【なぜアーマチュアを鎖の配下へ付け替えないのか】
    /// 付け替えると Hips 以下のボーンパスが
    /// AnimPoseBodyRotateRig/Y/X/Z/Armature/Hips/... に変わります。
    /// アニメーションクリップのバインディングはパス文字列で解決されるため、
    /// 既存のポーズクリップが全滅します（MotionBuilder は binding.path をそのまま複製します）。
    /// さらに VRCFury の ArmatureLink は Avatar アセットの m_TOS
    /// （インポート時に焼かれたパス表）から avatarObject.Find("Armature/Hips/...") で
    /// ボーンを引くため、パスが変わるとビルド自体が失敗します。
    /// 制約なら Transform の親子関係は一切変わらないので、この問題が起きません。
    ///
    /// 親から Y → X → Z の順に並べているため、合成結果は
    /// Quaternion.Euler(x, y, z)（= Ry * Rx * Rz）と一致します。
    /// 焼き込み方式と同じ角度順になるので、ラジアルの挙動は変わりません。
    ///
    /// 必要なクリップは 3 軸 * Steps 本だけで、ポーズ数に依存しません。
    /// 軸ごとに独立した Transform なので、組み合わせ爆発も起きません。
    /// </summary>
    public static class BodyRotationRigBuilder
    {
        public const string AxisXName = "X";
        public const string AxisYName = "Y";
        public const string AxisZName = "Z";

        /// <summary>
        /// リグの親子順。Quaternion.Euler の適用順（Y → X → Z）に合わせています。
        /// </summary>
        static readonly string[] AxisOrder = { AxisYName, AxisXName, AxisZName };

        /// <summary>
        /// 支点から見たアーマチュアの位置を持つ Transform の名前。
        ///
        /// PositionConstraint の translationOffset はソースの回転で回されないため、
        /// オフセット側を鎖の子にして一緒に回す必要があります。
        /// </summary>
        const string OffsetName = "Offset";

        /// <summary>
        /// 高さスライダーで上下させる Transform の名前。
        ///
        /// 回転チェーン（Y → X → Z）の外側、つまり回らない位置に置きます。
        /// ポーズクリップの Root Transform Position (Y) はアーマチュアの
        /// ローカル空間で足されるため、アーマチュアを回すと高さの向きも一緒に傾きます。
        /// 体を横倒しにしたときに高さスライダーが横方向の移動になってしまうのはそのためです。
        /// ここで動かせば、回転の有無に関わらず常にアバターの真上へ動きます。
        ///
        /// 支点（Hips）より上に置いているため、上下させると回転の支点も一緒に動きます。
        /// 支点は本来 Hips の位置なので、これは正しい挙動です。
        /// </summary>
        const string HeightName = "Height";

        /// <summary>
        /// アバターに回転リグを作成し、アーマチュアを制約で追従させます。
        /// 既に作成済みの場合は何もせず、既存のリグを返します。
        /// </summary>
        /// <param name="avatarRoot">アバターのルート</param>
        /// <returns>作成したリグのルート Transform。アーマチュアが無い場合は null</returns>
        public static Transform EnsureRig(GameObject avatarRoot)
        {
            return EnsureRig(avatarRoot, false);
        }

        public static Transform EnsureRig(GameObject avatarRoot, bool includeFreezeAnchor)
        {
            return EnsureRig(avatarRoot, includeFreezeAnchor, false);
        }

        public static Transform EnsureRig(GameObject avatarRoot, bool includeFreezeAnchor, bool includeFreezeLateJoinSync)
        {
            if (avatarRoot == null)
            {
                throw new ArgumentNullException(nameof(avatarRoot));
            }

            var wantLateJoinSync = includeFreezeAnchor && includeFreezeLateJoinSync;

            var existing = avatarRoot.transform.Find(ConstVariables.BodyRotationRigRootName);
            if (existing != null)
            {
                string invalidReason;
                if (IsRigValid(avatarRoot, existing, FindArmatureRoot(avatarRoot), includeFreezeAnchor, wantLateJoinSync, out invalidReason))
                {
                    if (includeFreezeAnchor)
                    {
                        EnsureSkinnedMeshAnchors(avatarRoot, FindArmatureRoot(avatarRoot));
                    }
                    return existing;
                }

                Debug.LogWarning(
                    "AvatarPoseLibrary: Rebuilding the body rotation rig. " + invalidReason);
                DestroyRig(avatarRoot);
            }

            var armature = FindArmatureRoot(avatarRoot);
            if (armature == null)
            {
                Debug.LogWarning(
                    "AvatarPoseLibrary: Could not find the armature root for the body rotation rig. " +
                    "Body rotation and avatar freeze are disabled for this avatar.");
                return null;
            }

            var hips = FindHips(avatarRoot);
            if (hips == null)
            {
                Debug.LogWarning(
                    "AvatarPoseLibrary: Could not find the Hips bone. " +
                    "The body rotation rig will pivot around the armature root instead.");
            }

            var pivotWorld = hips != null ? hips.position : armature.position;

            var rigRoot = new GameObject(ConstVariables.BodyRotationRigRootName);
            rigRoot.transform.SetParent(avatarRoot.transform, false);
            rigRoot.transform.position = pivotWorld;

            var leaf = CreateChild(rigRoot.transform, HeightName);
            foreach (var axisName in AxisOrder)
            {
                leaf = CreateChild(leaf, axisName);
            }

            var offset = CreateChild(leaf, OffsetName);
            offset.position = armature.position;

            if (includeFreezeAnchor)
            {
                var freezeAnchor = CreateFreezeAnchor(avatarRoot.transform, offset, leaf, wantLateJoinSync);
                AttachConstraints(armature, freezeAnchor, freezeAnchor);
                EnsureSkinnedMeshAnchors(avatarRoot, armature);
            }
            else
            {
                AttachConstraints(armature, leaf, offset);
            }

            return rigRoot.transform;
        }

        static readonly HumanBodyBones[] FreezeSnapshotBones =
        {
            HumanBodyBones.Hips,
            HumanBodyBones.Spine,
            HumanBodyBones.Chest,
            HumanBodyBones.UpperChest,
            HumanBodyBones.Neck,
            HumanBodyBones.Head,
            HumanBodyBones.LeftShoulder,
            HumanBodyBones.LeftUpperArm,
            HumanBodyBones.LeftLowerArm,
            HumanBodyBones.LeftHand,
            HumanBodyBones.LeftThumbProximal,
            HumanBodyBones.LeftThumbIntermediate,
            HumanBodyBones.LeftThumbDistal,
            HumanBodyBones.LeftIndexProximal,
            HumanBodyBones.LeftIndexIntermediate,
            HumanBodyBones.LeftIndexDistal,
            HumanBodyBones.LeftMiddleProximal,
            HumanBodyBones.LeftMiddleIntermediate,
            HumanBodyBones.LeftMiddleDistal,
            HumanBodyBones.LeftRingProximal,
            HumanBodyBones.LeftRingIntermediate,
            HumanBodyBones.LeftRingDistal,
            HumanBodyBones.LeftLittleProximal,
            HumanBodyBones.LeftLittleIntermediate,
            HumanBodyBones.LeftLittleDistal,
            HumanBodyBones.RightShoulder,
            HumanBodyBones.RightUpperArm,
            HumanBodyBones.RightLowerArm,
            HumanBodyBones.RightHand,
            HumanBodyBones.RightThumbProximal,
            HumanBodyBones.RightThumbIntermediate,
            HumanBodyBones.RightThumbDistal,
            HumanBodyBones.RightIndexProximal,
            HumanBodyBones.RightIndexIntermediate,
            HumanBodyBones.RightIndexDistal,
            HumanBodyBones.RightMiddleProximal,
            HumanBodyBones.RightMiddleIntermediate,
            HumanBodyBones.RightMiddleDistal,
            HumanBodyBones.RightRingProximal,
            HumanBodyBones.RightRingIntermediate,
            HumanBodyBones.RightRingDistal,
            HumanBodyBones.RightLittleProximal,
            HumanBodyBones.RightLittleIntermediate,
            HumanBodyBones.RightLittleDistal,
            HumanBodyBones.LeftUpperLeg,
            HumanBodyBones.LeftLowerLeg,
            HumanBodyBones.LeftFoot,
            HumanBodyBones.LeftToes,
            HumanBodyBones.RightUpperLeg,
            HumanBodyBones.RightLowerLeg,
            HumanBodyBones.RightFoot,
            HumanBodyBones.RightToes,
        };

        const string FreezeBoneHelperPrefix = "Bone_";

        static Transform CreateFreezeAnchor(Transform avatarRoot, Transform offsetSource, Transform rotationRef, bool includeLateJoinSync)
        {
            var existingAnchor = avatarRoot.Find(ConstVariables.AvatarFreezeAnchorName);
            if (existingAnchor != null)
            {
                UnityEngine.Object.DestroyImmediate(existingAnchor.gameObject);
            }

            var anchorObj = new GameObject(ConstVariables.AvatarFreezeAnchorName);
            var anchor = anchorObj.transform;
            anchor.SetParent(avatarRoot, false);
            anchor.position = offsetSource.position;
            anchor.rotation = rotationRef.rotation;
            anchor.localScale = Vector3.one;

            var pc = anchorObj.AddComponent<VRCParentConstraint>();
            pc.TargetTransform = null;
            pc.PositionAtRest = anchor.localPosition;
            pc.RotationAtRest = anchor.localRotation.eulerAngles;
            pc.AffectsPositionX = true;
            pc.AffectsPositionY = true;
            pc.AffectsPositionZ = true;
            pc.AffectsRotationX = true;
            pc.AffectsRotationY = true;
            pc.AffectsRotationZ = true;
            pc.GlobalWeight = 1f;
            pc.FreezeToWorld = false;
            pc.RebakeOffsetsWhenUnfrozen = false;
            pc.Sources.Add(new VRCConstraintSource(offsetSource, 1f, Vector3.zero, Vector3.zero));
            if (includeLateJoinSync)
            {
                var remoteAnchor = FreezeLateJoinSyncBuilder.EnsureWorldSyncRig(avatarRoot, anchor);
                if (remoteAnchor != null)
                {
                    pc.Sources.Add(new VRCConstraintSource(remoteAnchor, 0f, Vector3.zero, Vector3.zero));
                }
            }
            else
            {
                FreezeLateJoinSyncBuilder.DestroyWorldSyncRig(avatarRoot);
            }
            pc.Locked = true;
            pc.IsActive = true;

            CreateFreezeBoneConstraints(avatarRoot, anchor);

            return anchor;
        }

        /// <summary>
        /// 主要 Humanoid ボーン（腰・背骨・首・頭・両腕・両脚）それぞれに対し、
        /// AnimPoseFreezeAnchor 配下の専用ヘルパーから TargetTransform 経由で
        /// ワールド固定（FreezeToWorld）できる VRCConstraint を配置します。
        ///
        /// 【重要：VRChat ランタイム（Application.isPlaying == true）における制約仕様】
        /// ・VRCConstraintBase.OnDisable() は Play モード／VRChat 実機では UnregisterConstraint() を
        ///   呼ばず早期リターンするため、m_Enabled=false や IsActive=false へ直接落とすだけでは
        ///   ネイティブ側の FreezeToWorldHasTrs キャッシュがクリアされず、2回目以降の再固定が
        ///   1回目の場所・ポーズへ戻ってしまいます。
        /// ・そのため全ヘルパーを常に m_Enabled=true（スポーン時に Start() で即登録・0F 遅延）とし、
        ///   非固定時は IsActive=false・Affects*=false（負荷ゼロ・干渉ゼロ）、
        ///   固定時は IsActive=true・GlobalWeight=1・FreezeToWorld=true・Affects*=true（0F で生ポーズを固定）、
        ///   解除直後の短時間（ResetCache: 0.08s）だけ IsActive=true・GlobalWeight=0・FreezeToWorld=false・
        ///   Affects*=false で VRCConstraintJob を通過させて FreezeToWorldHasTrs を確実に false へ
        ///   クリアしつつ全軸オフ（AtRest フラッシュゼロ）でボーンに一切干渉しない構成にします。
        /// ・ボーン本体ではなくヘルパー GameObject に制約を置くことで、
        ///   既存ギミックの制約や PhysBone との衝突・バインディング競合を防ぎます。
        /// </summary>
        static void CreateFreezeBoneConstraints(Transform avatarRoot, Transform anchor)
        {
            var animator = avatarRoot.GetComponent<Animator>();
            if (animator == null || !animator.isHuman)
            {
                return;
            }

            foreach (var boneId in FreezeSnapshotBones)
            {
                var boneTransform = animator.GetBoneTransform(boneId);
                if (boneTransform == null)
                {
                    continue;
                }

                var helperObj = new GameObject(FreezeBoneHelperPrefix + boneId);
                helperObj.transform.SetParent(anchor, false);
                helperObj.transform.localPosition = Vector3.zero;
                helperObj.transform.localRotation = Quaternion.identity;
                helperObj.transform.localScale = Vector3.one;

                if (boneId == HumanBodyBones.Hips)
                {
                    var bpc = helperObj.AddComponent<VRCParentConstraint>();
                    bpc.TargetTransform = boneTransform;
                    bpc.PositionAtRest = boneTransform.localPosition;
                    bpc.RotationAtRest = boneTransform.localRotation.eulerAngles;
                    bpc.AffectsPositionX = false;
                    bpc.AffectsPositionY = false;
                    bpc.AffectsPositionZ = false;
                    bpc.AffectsRotationX = false;
                    bpc.AffectsRotationY = false;
                    bpc.AffectsRotationZ = false;
                    bpc.Sources.Add(new VRCConstraintSource(avatarRoot, 1f, Vector3.zero, Vector3.zero));
                    bpc.Locked = true;
                    bpc.RebakeOffsetsWhenUnfrozen = false;
                    bpc.IsActive = false;
                    bpc.GlobalWeight = 0f;
                    bpc.FreezeToWorld = false;
                    bpc.enabled = true;
                }
                else
                {
                    var brc = helperObj.AddComponent<VRCRotationConstraint>();
                    brc.TargetTransform = boneTransform;
                    brc.RotationAtRest = boneTransform.localRotation.eulerAngles;
                    brc.AffectsRotationX = false;
                    brc.AffectsRotationY = false;
                    brc.AffectsRotationZ = false;
                    brc.Sources.Add(new VRCConstraintSource(avatarRoot, 1f, Vector3.zero, Vector3.zero));
                    brc.Locked = true;
                    brc.RebakeOffsetsWhenUnfrozen = false;
                    brc.IsActive = false;
                    brc.GlobalWeight = 0f;
                    brc.FreezeToWorld = false;
                    brc.enabled = true;
                }
            }
        }

        /// <summary>
        /// Avatar Freeze 中にプレイヤーが遠くへ歩いてもメッシュがカリング・暗転しないよう、
        /// rootBone が未設定（または Armature 外）の SkinnedMeshRenderer を Hips 基準に固定し、
        /// probeAnchor 未設定のものへ Chest / Hips を設定します。
        /// Modular Avatar 等で後から統合された衣装メッシュも含めて保護するため、
        /// 最適化フェーズ前にも呼び出せます。
        /// </summary>
        public static void EnsureSkinnedMeshAnchors(GameObject avatarRoot)
        {
            if (avatarRoot == null)
            {
                return;
            }
            EnsureSkinnedMeshAnchors(avatarRoot, FindArmatureRoot(avatarRoot));
        }

        static void EnsureSkinnedMeshAnchors(GameObject avatarRoot, Transform armature)
        {
            if (avatarRoot == null || armature == null)
            {
                return;
            }

            var hips = FindHips(avatarRoot);
            if (hips == null)
            {
                return;
            }

            var animator = avatarRoot.GetComponent<Animator>();
            Transform probeBone = null;
            if (animator != null)
            {
                // Keep FX curves (including VRCParentConstraint.FreezeToWorld) evaluating even when
                // the frozen decoy is out of the camera frustum (e.g. far behind the walking player).
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                if (animator.isHuman)
                {
                    probeBone = animator.GetBoneTransform(HumanBodyBones.Chest);
                }
            }
            if (probeBone == null)
            {
                probeBone = hips;
            }

            foreach (var smr in avatarRoot.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (smr == null)
                {
                    continue;
                }

                if (smr.rootBone == null || !smr.rootBone.IsChildOf(armature))
                {
                    var worldBounds = smr.bounds;
                    smr.rootBone = hips;
                    var localCenter = hips.InverseTransformPoint(worldBounds.center);
                    var extents = worldBounds.extents;
                    var m = hips.worldToLocalMatrix;
                    var localExtents = new Vector3(
                        Mathf.Abs(m.m00) * extents.x + Mathf.Abs(m.m01) * extents.y + Mathf.Abs(m.m02) * extents.z,
                        Mathf.Abs(m.m10) * extents.x + Mathf.Abs(m.m11) * extents.y + Mathf.Abs(m.m12) * extents.z,
                        Mathf.Abs(m.m20) * extents.x + Mathf.Abs(m.m21) * extents.y + Mathf.Abs(m.m22) * extents.z);
                    smr.localBounds = new Bounds(localCenter, localExtents * 2f);
                }

                if (smr.probeAnchor == null)
                {
                    smr.probeAnchor = probeBone;
                }
            }
        }

        /// <summary>
        /// 既存のリグが、この方式で作った通りの形になっているかを調べます。
        ///
        /// 見るのは「鎖が揃っているか」と「アーマチュアがその鎖に追従しているか」の 2 点です。
        /// どちらが欠けても体は回らないため、作り直して復帰させます。
        /// </summary>
        /// <param name="rig">調べるリグのルート</param>
        /// <param name="armature">アバタールート直下のアーマチュア。解決できなければ null</param>
        /// <param name="reason">壊れていると判断した理由。警告にそのまま出します</param>
        static bool IsRigValid(GameObject avatarRoot, Transform rig, Transform armature, bool includeFreezeAnchor, bool includeFreezeLateJoinSync, out string reason)
        {
            var leaf = rig.Find(HeightName);
            if (leaf == null)
            {
                reason = $"The rig '{rig.name}' has no '{HeightName}' transform.";
                return false;
            }

            foreach (var axisName in AxisOrder)
            {
                leaf = leaf.Find(axisName);
                if (leaf == null)
                {
                    reason = $"The rig '{rig.name}' has no '{axisName}' transform.";
                    return false;
                }
            }

            var offset = leaf.Find(OffsetName);
            if (offset == null)
            {
                reason = $"The rig '{rig.name}' has no '{OffsetName}' transform.";
                return false;
            }

            if (armature == null)
            {
                reason = "The armature root could not be resolved from the rig.";
                return false;
            }

            if (armature == rig || armature.IsChildOf(rig))
            {
                reason = $"The armature '{armature.name}' is parented under the rig.";
                return false;
            }

            Transform expectedRotSource = leaf;
            Transform expectedPosSource = offset;
            if (includeFreezeAnchor)
            {
                var anchor = avatarRoot.transform.Find(ConstVariables.AvatarFreezeAnchorName);
                if (anchor == null)
                {
                    reason = $"Missing '{ConstVariables.AvatarFreezeAnchorName}' for avatar freeze.";
                    return false;
                }
                var pc = anchor.GetComponent<VRCParentConstraint>();
                if (pc == null || !pc.IsActive || !pc.Locked || !UsesSource(pc, offset))
                {
                    reason = $"'{ConstVariables.AvatarFreezeAnchorName}' does not have a valid VRCParentConstraint driven by the rig.";
                    return false;
                }
                var animator = avatarRoot.GetComponent<Animator>();
                if (animator != null && animator.isHuman)
                {
                    foreach (var boneId in FreezeSnapshotBones)
                    {
                        var boneTransform = animator.GetBoneTransform(boneId);
                        if (boneTransform == null)
                        {
                            continue;
                        }

                        var helper = anchor.Find(FreezeBoneHelperPrefix + boneId);
                        if (boneId == HumanBodyBones.Hips)
                        {
                            var hipsPc = helper != null ? helper.GetComponent<VRCParentConstraint>() : null;
                            if (hipsPc == null || hipsPc.TargetTransform != boneTransform || !hipsPc.Locked ||
                                !hipsPc.enabled || hipsPc.AffectsPositionX || hipsPc.AffectsRotationX)
                            {
                                reason = $"'{ConstVariables.AvatarFreezeAnchorName}' per-bone live pose freeze constraints need rebuild.";
                                return false;
                            }
                        }
                        else
                        {
                            var brc = helper != null ? helper.GetComponent<VRCRotationConstraint>() : null;
                            if (brc == null || brc.TargetTransform != boneTransform || !brc.Locked ||
                                !brc.enabled || brc.AffectsRotationX)
                            {
                                reason = $"'{ConstVariables.AvatarFreezeAnchorName}' missing or invalid freeze constraint for '{boneId}'.";
                                return false;
                            }
                        }
                    }
                }
                if (includeFreezeLateJoinSync)
                {
                    Transform remoteAnchor;
                    if (!FreezeLateJoinSyncBuilder.IsWorldSyncRigValid(avatarRoot.transform, anchor, out remoteAnchor, out reason))
                    {
                        return false;
                    }
                }
                expectedRotSource = anchor;
                expectedPosSource = anchor;
            }

            var hasRotation = false;
            foreach (var constraint in armature.GetComponents<UnityEngine.Animations.RotationConstraint>())
            {
                if (!UsesLegacySource(constraint, expectedRotSource))
                {
                    continue;
                }

                if (!constraint.locked)
                {
                    reason = $"'{armature.name}' has a RotationConstraint driven by the rig, but it is not locked.";
                    return false;
                }

                if (!constraint.constraintActive || constraint.weight <= 0f)
                {
                    reason = $"'{armature.name}' has a RotationConstraint driven by the rig, but it is inactive or its weight is 0.";
                    return false;
                }

                hasRotation = true;
                break;
            }

            if (!hasRotation)
            {
                reason = $"'{armature.name}' has no RotationConstraint driven by the rig.";
                return false;
            }

            var hasPosition = false;
            foreach (var constraint in armature.GetComponents<UnityEngine.Animations.PositionConstraint>())
            {
                if (!UsesLegacySource(constraint, expectedPosSource))
                {
                    continue;
                }

                if (!constraint.locked)
                {
                    reason = $"'{armature.name}' has a PositionConstraint driven by the rig, but it is not locked.";
                    return false;
                }

                if (!constraint.constraintActive || constraint.weight <= 0f)
                {
                    reason = $"'{armature.name}' has a PositionConstraint driven by the rig, but it is inactive or its weight is 0.";
                    return false;
                }

                hasPosition = true;
                break;
            }

            if (!hasPosition)
            {
                reason = $"'{armature.name}' has no PositionConstraint driven by the rig.";
                return false;
            }

            reason = null;
            return true;
        }

        static Transform CreateChild(Transform parent, string name)
        {
            var child = new GameObject(name);
            child.transform.SetParent(parent, false);
            child.transform.localPosition = Vector3.zero;
            child.transform.localRotation = Quaternion.identity;
            child.transform.localScale = Vector3.one;
            return child.transform;
        }

        /// <summary>
        /// アーマチュアを鎖へ追従させます。
        ///
        /// 鎖の末端は「支点を中心に回したときのアーマチュアの姿勢」を表すので、
        /// 回転をそのまま写せば Hips を支点にした剛体回転になります。
        /// 支点が原点と一致しないため、回転だけでは体が弧を描いてずれます。
        /// そのぶんは鎖の内側に置いた Offset（支点から見たアーマチュアの位置）で
        /// 打ち消します。Offset は鎖と一緒に回るので、位置制約はこれを写すだけです。
        ///
        /// 元から付いている制約を壊さないよう、既存コンポーネントは再利用せず
        /// 必ず新しいものを追加します（DestroyRig 側で自分のものだけ外します）。
        /// </summary>
        static void AttachConstraints(Transform armature, Transform source, Transform offset)
        {
            // 鎖はまだ無回転なので、この時点の姿勢がそのまま「無回転時の基準」になります。
            var restRotation = armature.rotation;
            var inverseSource = Quaternion.Inverse(source.rotation);

            // 同じ種類の制約は 1 オブジェクトに 1 つしか付きません
            // （DisallowMultipleComponent）。既に付いている場合は AddComponent が null を返し、
            // そのまま設定すると NullReferenceException でビルドが止まります。
            // VRCFury の ArmatureLink などが先に付けている場合があるため、再利用します。
            var rotation = GetOrAddRotationConstraint(armature);
            // Unity の制約は constraintActive が既定で false なので必ず立てます。
            rotation.constraintActive = true;
            rotation.weight = 1f;
            // 再利用した制約が無効（enabled = false）のまま残っている場合があります。
            // 無効なコンポーネントは制約を解かないため、constraintActive も weight も
            // 立っているのに鎖だけが回って体が付いてこない、という状態になります。
            // 見た目からは原因が分からないので、ここで必ず有効にします。
            rotation.enabled = true;
            // 軸の除外が残っていると、その軸だけ回り切らないため解除します。
            rotation.rotationAxis =
                UnityEngine.Animations.Axis.X |
                UnityEngine.Animations.Axis.Y |
                UnityEngine.Animations.Axis.Z;
            // target.rotation = source.rotation * offset になるので、
            // 無回転時に元の姿勢へ戻るよう offset を決めます。
            rotation.rotationOffset = (inverseSource * restRotation).eulerAngles;
            // Locked を立てないと、アーマチュアが動くたびに
            // 上のオフセットを今の姿勢から計算し直し、支点がずれます。
            // 値は必ずオフセットを書き終えてから固めます。
            rotation.locked = true;
            EnsureSingleSource(rotation, source);

            var position = GetOrAddPositionConstraint(armature);
            position.constraintActive = true;
            position.weight = 1f;
            // 回転側と同じ理由で、無効なままの制約を有効に戻します。
            // 位置が効かないと、体を傾けたときに支点から弧を描いてずれます。
            position.enabled = true;
            position.translationAxis =
                UnityEngine.Animations.Axis.X |
                UnityEngine.Animations.Axis.Y |
                UnityEngine.Animations.Axis.Z;
            // オフセットは鎖の内側で既に回っているので、ここでは何も足しません。
            position.translationOffset = Vector3.zero;
            position.locked = true;
            EnsureSingleSource(position, offset);
        }

        /// <summary>
        /// アーマチュアに付ける回転制約を取得します。
        ///
        /// RotationConstraint は 1 オブジェクトに 1 つしか付かないため、
        /// 既に付いている場合は AddComponent が null を返します。
        /// VRCFury の ArmatureLink などが先に付けている場合があるので、
        /// その場合は再利用し、設定をこのリグ向けに上書きします。
        /// </summary>
        static UnityEngine.Animations.RotationConstraint GetOrAddRotationConstraint(Transform armature)
        {
            var existing = armature.GetComponent<UnityEngine.Animations.RotationConstraint>();
            if (existing != null)
            {
                Debug.LogWarning(
                    "AvatarPoseLibrary: The armature root '" + armature.name + "' already has a " +
                    "RotationConstraint. It is reused for body rotation, so its previous sources, " +
                    "offset and excluded axes are replaced.");
                return existing;
            }

            return armature.gameObject.AddComponent<UnityEngine.Animations.RotationConstraint>();
        }

        /// <summary>
        /// アーマチュアに付ける位置制約を取得します。
        ///
        /// 体の位置は支点を中心に回るため、この制約で固定します。
        /// 既存のものを再利用する場合、ルートモーションや
        /// 「足元に合わせる」設定と競合する可能性があります。
        /// </summary>
        static UnityEngine.Animations.PositionConstraint GetOrAddPositionConstraint(Transform armature)
        {
            var existing = armature.GetComponent<UnityEngine.Animations.PositionConstraint>();
            if (existing != null)
            {
                Debug.LogWarning(
                    "AvatarPoseLibrary: The armature root '" + armature.name + "' already has a " +
                    "PositionConstraint. It is reused for body rotation, so its previous sources " +
                    "and offset are replaced. Root motion or a move-to-feet setup may be overridden.");
                return existing;
            }

            return armature.gameObject.AddComponent<UnityEngine.Animations.PositionConstraint>();
        }

        /// <summary>
        /// 制約のソースを 1 本だけにします。
        ///
        /// Sources は構造体なので、一度変数へ受けると書き換えが制約へ反映されません。
        /// 制約そのものを受け取り、フィールドを直接触ります。
        /// </summary>
        static void EnsureSingleSource(UnityEngine.Animations.RotationConstraint constraint, Transform source)
        {
            constraint.SetSources(new List<UnityEngine.Animations.ConstraintSource>
            {
                new UnityEngine.Animations.ConstraintSource
                {
                    sourceTransform = source,
                    weight = 1f,
                },
            });
        }

        static void EnsureSingleSource(UnityEngine.Animations.PositionConstraint constraint, Transform source)
        {
            constraint.SetSources(new List<UnityEngine.Animations.ConstraintSource>
            {
                new UnityEngine.Animations.ConstraintSource
                {
                    sourceTransform = source,
                    weight = 1f,
                },
            });
        }

        /// <summary>
        /// 軸名から、アバタールートを基準としたバインディングパスを返します。
        /// </summary>
        public static string BindingPath(string axisName)
        {
            var index = Array.IndexOf(AxisOrder, axisName);
            if (index < 0)
            {
                throw new ArgumentException($"Unknown body rotation axis: {axisName}", nameof(axisName));
            }

            var parts = new List<string>
            {
                ConstVariables.BodyRotationRigRootName,
                HeightName,
            };
            for (var i = 0; i <= index; i++)
            {
                parts.Add(AxisOrder[i]);
            }

            return string.Join("/", parts);
        }

        /// <summary>
        /// 高さ用 Transform のバインディングパス。
        /// 回転軸ではないため <see cref="BindingPath"/> では扱えません。
        /// </summary>
        static string HeightBindingPath =>
            $"{ConstVariables.BodyRotationRigRootName}/{HeightName}";

        /// <summary>
        /// Hips を含む、アバタールート直下の Transform を返します。
        /// 通常は Armature オブジェクトです。
        /// </summary>
        static Transform FindArmatureRoot(GameObject avatarRoot)
        {
            var hips = FindHips(avatarRoot);
            if (hips == null)
            {
                return null;
            }

            // Hips から親をたどり、アバタールート直下の Transform を探します。
            var current = hips;
            while (current.parent != null && current.parent != avatarRoot.transform)
            {
                current = current.parent;
            }

            if (current.parent != avatarRoot.transform)
            {
                return null;
            }

            return current;
        }

        /// <summary>
        /// Hips ボーンを探します。Animator から取得できない場合は名前で探索します。
        /// </summary>
        static Transform FindHips(GameObject avatarRoot)
        {
            var animator = avatarRoot.GetComponent<Animator>();
            if (animator != null && animator.isHuman)
            {
                var bone = animator.GetBoneTransform(HumanBodyBones.Hips);
                if (bone != null)
                {
                    return bone;
                }
            }

            foreach (var child in avatarRoot.GetComponentsInChildren<Transform>(true))
            {
                if (child == avatarRoot.transform)
                {
                    continue;
                }

                if (string.Equals(child.name, "Hips", StringComparison.OrdinalIgnoreCase))
                {
                    return child;
                }
            }

            return null;
        }

        /// <summary>
        /// 回転専用の AnimatorController を組み立てます。
        ///
        /// ポーズ側とは別コントローラーとしてマージします。
        /// Write Defaults を必ず false で扱う必要があるため、
        /// Modular Avatar の Write Defaults 自動一致（matchAvatarWriteDefaults）を
        /// 無効にしてマージできるよう、独立させています。
        /// </summary>
        public static AnimatorController BuildAnimator(AvatarPoseData poseLibrary)
        {
            return BuildAnimator(poseLibrary, null);
        }

        /// <summary>
        /// 回転専用の AnimatorController を組み立てます。
        ///
        /// <paramref name="avatarRoot"/> を渡すと、アーマチュアの制約を常時有効に保つ
        /// カーブも一緒に焼き込みます（<see cref="AddConstraintEnableCurves"/> を参照）。
        /// </summary>
        public static AnimatorController BuildAnimator(AvatarPoseData poseLibrary, GameObject avatarRoot)
        {
            var controller = new AnimatorController();

            if (poseLibrary.UseBodyRotationParam)
            {
                foreach (var axis in ConstVariables.BodyRotationAxes)
                {
                    // 既定値は式パラメーター・BaseAnimator 側と必ず揃えます。
                    // ずれるとレイヤー起動直後に体が片側へ傾いた状態で始まります。
                    // X/Z の無回転は 0、Y の無回転は 0.5 です。
                    // 体の回転が無効なライブラリでは宣言しません（高さだけのリグで
                    // 未使用の同期 Float パラメーターを 3 つ消費しないため）。
                    controller.AddParameter(new AnimatorControllerParameter
                    {
                        name = $"{axis.ParameterPrefix}_{poseLibrary.Guid}",
                        type = AnimatorControllerParameterType.Float,
                        defaultFloat = axis.NeutralValue,
                    });
                }
            }

            // ポーズ選択中だけ回転・高さを反映するためのゲートに使います。
            // 軸レイヤーは常にこのパラメーターを参照するため、高さの有無に関係なく追加します。
            controller.AddParameter(
                $"{ConstVariables.OnPlayParamPrefix}_{poseLibrary.Guid}",
                AnimatorControllerParameterType.Float);

            if (UsesRigHeight(poseLibrary))
            {
                controller.AddParameter(new AnimatorControllerParameter
                {
                    name = $"{ConstVariables.HeightParamPrefix}_{poseLibrary.Guid}",
                    type = AnimatorControllerParameterType.Float,
                    defaultFloat = 0.5f,
                });
            }

            if (poseLibrary.UseAvatarFreeze)
            {
                controller.AddParameter(new AnimatorControllerParameter
                {
                    name = $"{ConstVariables.AvatarFreezeParamPrefix}_{poseLibrary.Guid}",
                    type = AnimatorControllerParameterType.Bool,
                    defaultBool = false,
                });

                if (poseLibrary.UseFreezeLateJoinSync)
                {
                    FreezeLateJoinSyncBuilder.AddWorldSyncParameters(controller, poseLibrary.Guid);
                }
            }

            AddLayers(controller, poseLibrary, ResolveConstraintBindingPath(avatarRoot), avatarRoot);
            BodyRotationPivotCurveBuilder.AddPivotLayer(controller, poseLibrary, avatarRoot);
            return controller;
        }

        /// <summary>
        /// FX アニメーターへ回転用レイヤーを 3 本追加します。
        /// 軸ごとに別レイヤー・別 Transform を動かすため、
        /// クリップ数は 3 * Steps 本で済みます。
        /// 高さスライダーが有効な場合は、これに高さ用のレイヤーを 1 本足します。
        /// </summary>
        public static void AddLayers(AnimatorController controller, AvatarPoseData poseLibrary)
        {
            AddLayers(controller, poseLibrary, null, null);
        }

        static void AddLayers(AnimatorController controller, AvatarPoseData poseLibrary, string constraintPath, GameObject avatarRoot)
        {
            // 回転軸・角度範囲は ConstVariables.BodyRotationAxes が唯一の定義元です。
            if (poseLibrary.UseBodyRotationParam)
            {
                foreach (var axis in ConstVariables.BodyRotationAxes)
                {
                    AddAxisLayer(controller, poseLibrary, axis, constraintPath);
                }
            }

            if (UsesRigHeight(poseLibrary))
            {
                AddHeightLayer(controller, poseLibrary, constraintPath);
            }

            if (poseLibrary.UseAvatarFreeze)
            {
                AddAvatarFreezeLayer(controller, poseLibrary, constraintPath, avatarRoot);
                if (poseLibrary.UseFreezeLateJoinSync &&
                    avatarRoot != null &&
                    avatarRoot.transform.Find(ConstVariables.AvatarFreezeWorldSyncRootName) != null)
                {
                    FreezeLateJoinSyncBuilder.AddWorldSyncLayers(controller, poseLibrary);
                }
            }
        }

        enum FreezeClipMode
        {
            Unfrozen,
            Frozen,
            ResetCache,
            FrozenPosePlay,
            RemoteWaitSync,
            RemoteSnap,
            RemoteFrozen,
            RemoteFrozenPosePlay,
        }

        const float FreezeCaptureDuration = 0.05f;
        const float FreezeResetCacheDuration = 0.08f;
        const float FreezeRemoteSnapDuration = 0.08f;

        static void AddAvatarFreezeLayer(AnimatorController controller, AvatarPoseData poseLibrary, string constraintPath, GameObject avatarRoot)
        {
            var freezeParam = $"{ConstVariables.AvatarFreezeParamPrefix}_{poseLibrary.Guid}";
            var playParam = $"{ConstVariables.OnPlayParamPrefix}_{poseLibrary.Guid}";
            var layerName = $"{ConstVariables.AvatarFreezeRigLayerPrefix}_{poseLibrary.Guid}";
            var useLateJoinSync = poseLibrary.UseFreezeLateJoinSync &&
                                  avatarRoot != null &&
                                  avatarRoot.transform.Find(ConstVariables.AvatarFreezeWorldSyncRootName) != null;

            var layer = new AnimatorControllerLayer
            {
                name = layerName,
                defaultWeight = 1f,
                stateMachine = new AnimatorStateMachine(),
                blendingMode = AnimatorLayerBlendingMode.Override,
            };
            controller.AddLayer(layer);

            var actualLayer = controller.layers[controller.layers.Length - 1];

            var unfrozenState = actualLayer.stateMachine.AddState("Unfrozen");
            unfrozenState.writeDefaultValues = false;
            unfrozenState.motion = BuildAvatarFreezeClip(FreezeClipMode.Unfrozen, constraintPath, avatarRoot, 1f / 60f, useLateJoinSync);
            actualLayer.stateMachine.defaultState = unfrozenState;

            // 固定開始直後の 0.05s で必ず 1 回、Anchor＋52ボーン（体22＋指30）の
            // 初期ポーズをネイティブ側 FreezeToWorldTrs へキャプチャする。
            // これにより、固定中に APL ポーズ／ラジアルを切り替えたあと 0% に戻しても
            // 常に「最初に Freeze を押した瞬間のポーズ」へ正確に復帰できる。
            var captureState = actualLayer.stateMachine.AddState("CaptureFreeze");
            captureState.writeDefaultValues = false;
            captureState.motion = BuildAvatarFreezeClip(FreezeClipMode.Frozen, constraintPath, avatarRoot, FreezeCaptureDuration, useLateJoinSync, "AnimPoseFreeze_Capture");

            // ポーズ未選択時（AnimPosePlay < 0.5 / ラジアル 0%）：
            // キャプチャ済みの初期ポーズ（FreezeToWorldTrs）を 52 ボーン制約で 1:1 静止保持する。
            var frozenState = actualLayer.stateMachine.AddState("Frozen");
            frozenState.writeDefaultValues = false;
            frozenState.motion = BuildAvatarFreezeClip(FreezeClipMode.Frozen, constraintPath, avatarRoot, 1f / 60f, useLateJoinSync);

            // 固定中＋APL ポーズ再生中（AnimPosePlay > 0.5）：
            // Anchor のみ FreezeToWorld=1 でワールド固定したまま、52 ボーン制約は
            // IsActive=0 / GlobalWeight=0 / FreezeToWorld=1 / Affects*=0 で一時休止する。
            // IsActive=0 の間は VRCConstraintJob が早期リターンするため負荷ゼロでポーズを自由に
            // 切り替えられ、同時に FreezeToWorldHasTrs と初期ポーズのキャッシュも保持され続ける。
            // ラジアルを 0% に戻すと Frozen へ即遷移して初期ポーズへそのまま復帰する。
            var frozenPosePlayState = actualLayer.stateMachine.AddState("FrozenPosePlay");
            frozenPosePlayState.writeDefaultValues = false;
            frozenPosePlayState.motion = BuildAvatarFreezeClip(FreezeClipMode.FrozenPosePlay, constraintPath, avatarRoot, 1f / 60f, useLateJoinSync);

            // 解除直後の短時間（0.08s）だけ IsActive=1 / FreezeToWorld=0 / GlobalWeight=0 / Affects*=0 で
            // VRCConstraintJob を確実に通過させ、Play モード／VRChat 実機でもネイティブ側の
            // FreezeToWorldHasTrs キャッシュを完全にクリアする（全軸オフのため AtRest フラッシュは 0）。
            // また exitTime 付きの多段ステート遷移のため AAO の EntryExitToBlendTree による縮退も防ぐ。
            var resetCacheState = actualLayer.stateMachine.AddState("ResetCache");
            resetCacheState.writeDefaultValues = false;
            resetCacheState.motion = BuildAvatarFreezeClip(FreezeClipMode.ResetCache, constraintPath, avatarRoot, FreezeResetCacheDuration, useLateJoinSync);

            if (!useLateJoinSync)
            {
                // Unfrozen -> CaptureFreeze（立ち・しゃがみ・伏せ・APLポーズいずれでも最初に初期ポーズを保存）
                var enter = unfrozenState.MakeTransition(captureState, false);
                enter.hasExitTime = false;
                enter.hasFixedDuration = true;
                enter.duration = 0f;
                enter.conditions = new[]
                {
                    new AnimatorCondition
                    {
                        mode = AnimatorConditionMode.If,
                        parameter = freezeParam,
                    }
                };
            }
            else
            {
                var sawUnfrozen = FreezeLateJoinSyncBuilder.SawUnfrozenParam(poseLibrary.Guid);
                var readyParam = FreezeLateJoinSyncBuilder.ReadyParam(poseLibrary.Guid);

                // Local Owner -> instant Frame-0 CaptureFreeze
                var enterLocal = unfrozenState.MakeTransition(captureState, false);
                enterLocal.hasExitTime = false;
                enterLocal.hasFixedDuration = true;
                enterLocal.duration = 0f;
                enterLocal.conditions = new[]
                {
                    new AnimatorCondition { mode = AnimatorConditionMode.If, parameter = freezeParam },
                    new AnimatorCondition { mode = AnimatorConditionMode.If, parameter = "IsLocal" },
                };

                // Existing Player (saw unfrozen for >= 3s) -> instant Frame-0 CaptureFreeze
                var enterExisting = unfrozenState.MakeTransition(captureState, false);
                enterExisting.hasExitTime = false;
                enterExisting.hasFixedDuration = true;
                enterExisting.duration = 0f;
                enterExisting.conditions = new[]
                {
                    new AnimatorCondition { mode = AnimatorConditionMode.If, parameter = freezeParam },
                    new AnimatorCondition { mode = AnimatorConditionMode.If, parameter = sawUnfrozen },
                };

                // Late Joiner -> wait for 12-bit world coordinates, then snap Anchor to RemoteAnchor (Place A)
                var remoteWaitState = actualLayer.stateMachine.AddState("RemoteWaitSync");
                remoteWaitState.writeDefaultValues = false;
                remoteWaitState.motion = BuildAvatarFreezeClip(FreezeClipMode.RemoteWaitSync, constraintPath, avatarRoot, 1f / 60f, true);

                var remoteSnapState = actualLayer.stateMachine.AddState("RemoteSnap");
                remoteSnapState.writeDefaultValues = false;
                remoteSnapState.motion = BuildAvatarFreezeClip(FreezeClipMode.RemoteSnap, constraintPath, avatarRoot, FreezeRemoteSnapDuration, true);

                var remoteCaptureState = actualLayer.stateMachine.AddState("RemoteCapture");
                remoteCaptureState.writeDefaultValues = false;
                remoteCaptureState.motion = BuildAvatarFreezeClip(FreezeClipMode.RemoteFrozen, constraintPath, avatarRoot, FreezeCaptureDuration, true, "AnimPoseFreeze_RemoteCapture");

                var remoteFrozenState = actualLayer.stateMachine.AddState("RemoteFrozen");
                remoteFrozenState.writeDefaultValues = false;
                remoteFrozenState.motion = BuildAvatarFreezeClip(FreezeClipMode.RemoteFrozen, constraintPath, avatarRoot, 1f / 60f, true);

                var remoteFrozenPosePlayState = actualLayer.stateMachine.AddState("RemoteFrozenPosePlay");
                remoteFrozenPosePlayState.writeDefaultValues = false;
                remoteFrozenPosePlayState.motion = BuildAvatarFreezeClip(FreezeClipMode.RemoteFrozenPosePlay, constraintPath, avatarRoot, 1f / 60f, true);

                AnimatorState remoteExitTarget = resetCacheState;
                AnimatorState remotePoseExitTarget = resetCacheState;

                var enterLate = unfrozenState.MakeTransition(remoteWaitState, false);
                enterLate.hasExitTime = false;
                enterLate.hasFixedDuration = true;
                enterLate.duration = 0f;
                enterLate.conditions = new[]
                {
                    new AnimatorCondition { mode = AnimatorConditionMode.If, parameter = freezeParam },
                    new AnimatorCondition { mode = AnimatorConditionMode.IfNot, parameter = "IsLocal" },
                    new AnimatorCondition { mode = AnimatorConditionMode.IfNot, parameter = sawUnfrozen },
                };

                var waitCancel = remoteWaitState.MakeTransition(resetCacheState, false);
                waitCancel.conditions = new[] { new AnimatorCondition { mode = AnimatorConditionMode.IfNot, parameter = freezeParam } };

                var waitToSnap = remoteWaitState.MakeTransition(remoteSnapState, false);
                waitToSnap.conditions = new[] { new AnimatorCondition { mode = AnimatorConditionMode.If, parameter = readyParam } };

                var snapCancel = remoteSnapState.MakeTransition(resetCacheState, false);
                snapCancel.conditions = new[] { new AnimatorCondition { mode = AnimatorConditionMode.IfNot, parameter = freezeParam } };

                var snapToCapture = remoteSnapState.MakeTransition(remoteCaptureState, true);
                snapToCapture.exitTime = 1f;

                var rCapCancel = remoteCaptureState.MakeTransition(resetCacheState, false);
                rCapCancel.conditions = new[] { new AnimatorCondition { mode = AnimatorConditionMode.IfNot, parameter = freezeParam } };

                var rCapToPose = remoteCaptureState.MakeTransition(remoteFrozenPosePlayState, true);
                rCapToPose.exitTime = 1f;
                rCapToPose.conditions = new[] { new AnimatorCondition { mode = AnimatorConditionMode.Greater, parameter = playParam, threshold = 0.5f } };

                var rCapToFrozen = remoteCaptureState.MakeTransition(remoteFrozenState, true);
                rCapToFrozen.exitTime = 1f;

                var rFrozenCancel = remoteFrozenState.MakeTransition(remoteExitTarget, false);
                rFrozenCancel.conditions = new[] { new AnimatorCondition { mode = AnimatorConditionMode.IfNot, parameter = freezeParam } };

                var rFrozenToPose = remoteFrozenState.MakeTransition(remoteFrozenPosePlayState, false);
                rFrozenToPose.conditions = new[] { new AnimatorCondition { mode = AnimatorConditionMode.Greater, parameter = playParam, threshold = 0.5f } };

                var rPoseCancel = remoteFrozenPosePlayState.MakeTransition(remotePoseExitTarget, false);
                rPoseCancel.conditions = new[] { new AnimatorCondition { mode = AnimatorConditionMode.IfNot, parameter = freezeParam } };

                var rPoseToFrozen = remoteFrozenPosePlayState.MakeTransition(remoteFrozenState, false);
                rPoseToFrozen.conditions = new[] { new AnimatorCondition { mode = AnimatorConditionMode.Less, parameter = playParam, threshold = 0.5f } };
            }

            // CaptureFreeze -> ResetCache（0.05s 以内に即解除された場合）
            var captureCancel = captureState.MakeTransition(resetCacheState, false);
            captureCancel.hasExitTime = false;
            captureCancel.hasFixedDuration = true;
            captureCancel.duration = 0f;
            captureCancel.conditions = new[]
            {
                new AnimatorCondition
                {
                    mode = AnimatorConditionMode.IfNot,
                    parameter = freezeParam,
                }
            };

            // CaptureFreeze -> FrozenPosePlay（すでに APL ポーズ再生中なら 0.05s 後にポーズ切替可能状態へ）
            var captureToPosePlay = captureState.MakeTransition(frozenPosePlayState, true);
            captureToPosePlay.hasExitTime = true;
            captureToPosePlay.exitTime = 1f;
            captureToPosePlay.hasFixedDuration = true;
            captureToPosePlay.duration = 0f;
            captureToPosePlay.conditions = new[]
            {
                new AnimatorCondition
                {
                    mode = AnimatorConditionMode.Greater,
                    parameter = playParam,
                    threshold = 0.5f,
                }
            };

            // CaptureFreeze -> Frozen（ポーズ未選択時はそのまま生ポーズ静止維持）
            var captureToFrozen = captureState.MakeTransition(frozenState, true);
            captureToFrozen.hasExitTime = true;
            captureToFrozen.exitTime = 1f;
            captureToFrozen.hasFixedDuration = true;
            captureToFrozen.duration = 0f;

            // Frozen -> ResetCache（解除、最優先）
            var exit = frozenState.MakeTransition(resetCacheState, false);
            exit.hasExitTime = false;
            exit.hasFixedDuration = true;
            exit.duration = 0f;
            exit.conditions = new[]
            {
                new AnimatorCondition
                {
                    mode = AnimatorConditionMode.IfNot,
                    parameter = freezeParam,
                }
            };

            // Frozen -> FrozenPosePlay（固定中に APL ポーズ選択／ラジアル操作で即切替、初期ポーズキャッシュ維持）
            var frozenToPosePlay = frozenState.MakeTransition(frozenPosePlayState, false);
            frozenToPosePlay.hasExitTime = false;
            frozenToPosePlay.hasFixedDuration = true;
            frozenToPosePlay.duration = 0f;
            frozenToPosePlay.conditions = new[]
            {
                new AnimatorCondition
                {
                    mode = AnimatorConditionMode.Greater,
                    parameter = playParam,
                    threshold = 0.5f,
                }
            };

            // FrozenPosePlay -> ResetCache（解除、最優先）
            var exitPosePlay = frozenPosePlayState.MakeTransition(resetCacheState, false);
            exitPosePlay.hasExitTime = false;
            exitPosePlay.hasFixedDuration = true;
            exitPosePlay.duration = 0f;
            exitPosePlay.conditions = new[]
            {
                new AnimatorCondition
                {
                    mode = AnimatorConditionMode.IfNot,
                    parameter = freezeParam,
                }
            };

            // FrozenPosePlay -> Frozen（ラジアル 0%／ポーズ解除時：キャッシュ済みの初期ポーズへ即復帰）
            var posePlayToFrozen = frozenPosePlayState.MakeTransition(frozenState, false);
            posePlayToFrozen.hasExitTime = false;
            posePlayToFrozen.hasFixedDuration = true;
            posePlayToFrozen.duration = 0f;
            posePlayToFrozen.conditions = new[]
            {
                new AnimatorCondition
                {
                    mode = AnimatorConditionMode.Less,
                    parameter = playParam,
                    threshold = 0.5f,
                }
            };

            var resetDone = resetCacheState.MakeTransition(unfrozenState, true);
            resetDone.hasExitTime = true;
            resetDone.exitTime = 1f;
            resetDone.hasFixedDuration = true;
            resetDone.duration = 0f;
        }

        static AnimationClip BuildAvatarFreezeClip(
            FreezeClipMode mode,
            string constraintPath,
            GameObject avatarRoot,
            float duration,
            bool useLateJoinSync,
            string clipNameOverride = null)
        {
            string clipName = clipNameOverride;
            if (string.IsNullOrEmpty(clipName))
            {
                switch (mode)
                {
                    case FreezeClipMode.Frozen:
                        clipName = "AnimPoseFreeze_On";
                        break;
                    case FreezeClipMode.ResetCache:
                        clipName = "AnimPoseFreeze_Reset";
                        break;
                    case FreezeClipMode.FrozenPosePlay:
                        clipName = "AnimPoseFreeze_PosePlay";
                        break;
                    case FreezeClipMode.RemoteWaitSync:
                        clipName = "AnimPoseFreeze_RemoteWait";
                        break;
                    case FreezeClipMode.RemoteSnap:
                        clipName = "AnimPoseFreeze_RemoteSnap";
                        break;
                    case FreezeClipMode.RemoteFrozen:
                        clipName = "AnimPoseFreeze_RemoteFrozen";
                        break;
                    case FreezeClipMode.RemoteFrozenPosePlay:
                        clipName = "AnimPoseFreeze_RemotePosePlay";
                        break;
                    default:
                        clipName = "AnimPoseFreeze_Off";
                        break;
                }
            }

            var clip = new AnimationClip
            {
                name = clipName,
                frameRate = 60f,
                legacy = false,
            };

            bool useRemoteAnchor = mode == FreezeClipMode.RemoteSnap ||
                                   mode == FreezeClipMode.RemoteFrozen ||
                                   mode == FreezeClipMode.RemoteFrozenPosePlay;
            bool anchorFrozen = mode == FreezeClipMode.Frozen ||
                                mode == FreezeClipMode.FrozenPosePlay;
            bool boneApplied = mode == FreezeClipMode.Frozen ||
                               mode == FreezeClipMode.RemoteFrozen;
            bool boneIsActive = mode == FreezeClipMode.Frozen ||
                                mode == FreezeClipMode.RemoteFrozen ||
                                mode == FreezeClipMode.ResetCache;
            // FrozenPosePlay / RemoteFrozenPosePlay 中は IsActive=0 かつ FreezeToWorld=1 を維持し、
            // ネイティブ側の初期ポーズキャッシュ（FreezeToWorldTrs）を壊さずにポーズ切替を許可する。
            bool boneKeepFreezeFlag = mode == FreezeClipMode.Frozen ||
                                      mode == FreezeClipMode.FrozenPosePlay ||
                                      mode == FreezeClipMode.RemoteFrozen ||
                                      mode == FreezeClipMode.RemoteFrozenPosePlay;
            float boneActiveVal = boneIsActive ? 1f : 0f;
            float boneApplyVal = boneApplied ? 1f : 0f;
            float boneFreezeFlagVal = boneKeepFreezeFlag ? 1f : 0f;

            var anchorPath = ConstVariables.AvatarFreezeAnchorName;
            SetConstant(clip, anchorPath, typeof(VRCParentConstraint), "m_Enabled", 1f, duration);
            SetConstant(clip, anchorPath, typeof(VRCParentConstraint), "IsActive", 1f, duration);
            SetConstant(clip, anchorPath, typeof(VRCParentConstraint), "Locked", 1f, duration);
            SetConstant(clip, anchorPath, typeof(VRCParentConstraint), "GlobalWeight", 1f, duration);
            SetConstant(clip, anchorPath, typeof(VRCParentConstraint), "RebakeOffsetsWhenUnfrozen", 0f, duration);
            SetConstant(clip, anchorPath, typeof(VRCParentConstraint), "FreezeToWorld", anchorFrozen ? 1f : 0f, duration);

            if (useLateJoinSync)
            {
                bool worldOriginActive = mode != FreezeClipMode.Unfrozen &&
                                         mode != FreezeClipMode.ResetCache;
                bool remoteYawActive = mode == FreezeClipMode.RemoteWaitSync || useRemoteAnchor;
                FreezeLateJoinSyncBuilder.AddAnchorAndWorldOriginCurves(
                    clip, useRemoteAnchor, worldOriginActive, remoteYawActive, duration);
            }

            var anchorTransform = avatarRoot != null ? avatarRoot.transform.Find(anchorPath) : null;
            if (anchorTransform != null)
            {
                for (int i = 0; i < anchorTransform.childCount; i++)
                {
                    var child = anchorTransform.GetChild(i);
                    if (child == null || !child.name.StartsWith(FreezeBoneHelperPrefix, StringComparison.Ordinal))
                    {
                        continue;
                    }

                    var helperPath = $"{anchorPath}/{child.name}";
                    if (child.GetComponent<VRCParentConstraint>() != null)
                    {
                        SetConstant(clip, helperPath, typeof(VRCParentConstraint), "m_Enabled", 1f, duration);
                        SetConstant(clip, helperPath, typeof(VRCParentConstraint), "IsActive", boneActiveVal, duration);
                        SetConstant(clip, helperPath, typeof(VRCParentConstraint), "Locked", 1f, duration);
                        SetConstant(clip, helperPath, typeof(VRCParentConstraint), "RebakeOffsetsWhenUnfrozen", 0f, duration);
                        SetConstant(clip, helperPath, typeof(VRCParentConstraint), "GlobalWeight", boneApplyVal, duration);
                        SetConstant(clip, helperPath, typeof(VRCParentConstraint), "FreezeToWorld", boneFreezeFlagVal, duration);
                        SetConstant(clip, helperPath, typeof(VRCParentConstraint), "AffectsPositionX", boneApplyVal, duration);
                        SetConstant(clip, helperPath, typeof(VRCParentConstraint), "AffectsPositionY", boneApplyVal, duration);
                        SetConstant(clip, helperPath, typeof(VRCParentConstraint), "AffectsPositionZ", boneApplyVal, duration);
                        SetConstant(clip, helperPath, typeof(VRCParentConstraint), "AffectsRotationX", boneApplyVal, duration);
                        SetConstant(clip, helperPath, typeof(VRCParentConstraint), "AffectsRotationY", boneApplyVal, duration);
                        SetConstant(clip, helperPath, typeof(VRCParentConstraint), "AffectsRotationZ", boneApplyVal, duration);
                    }
                    else if (child.GetComponent<VRCRotationConstraint>() != null)
                    {
                        SetConstant(clip, helperPath, typeof(VRCRotationConstraint), "m_Enabled", 1f, duration);
                        SetConstant(clip, helperPath, typeof(VRCRotationConstraint), "IsActive", boneActiveVal, duration);
                        SetConstant(clip, helperPath, typeof(VRCRotationConstraint), "Locked", 1f, duration);
                        SetConstant(clip, helperPath, typeof(VRCRotationConstraint), "RebakeOffsetsWhenUnfrozen", 0f, duration);
                        SetConstant(clip, helperPath, typeof(VRCRotationConstraint), "GlobalWeight", boneApplyVal, duration);
                        SetConstant(clip, helperPath, typeof(VRCRotationConstraint), "FreezeToWorld", boneFreezeFlagVal, duration);
                        SetConstant(clip, helperPath, typeof(VRCRotationConstraint), "AffectsRotationX", boneApplyVal, duration);
                        SetConstant(clip, helperPath, typeof(VRCRotationConstraint), "AffectsRotationY", boneApplyVal, duration);
                        SetConstant(clip, helperPath, typeof(VRCRotationConstraint), "AffectsRotationZ", boneApplyVal, duration);
                    }
                }
            }

            AddConstraintEnableCurves(clip, constraintPath, duration);

            return clip;
        }

        /// <summary>
        /// 高さスライダーをリグ側（回らない Transform）で動かすかどうかを返します。
        ///
        /// リグは FX アニメーターのレイヤーとして動くため、FX アニメーターが
        /// 無効なときは従来どおりポーズのクリップ側で高さを扱います。
        /// 呼び出し側は、この値とリグを作れたかどうかの両方を見てください。
        /// </summary>
        public static bool UsesRigHeight(AvatarPoseData poseLibrary)
        {
            return poseLibrary.enableHeightParam && poseLibrary.enableFxAnimator;
        }

        static void AddAxisLayer(
            AnimatorController controller,
            AvatarPoseData poseLibrary,
            ConstVariables.BodyRotationAxis axis,
            string constraintPath)
        {
            var parameter = $"{axis.ParameterPrefix}_{poseLibrary.Guid}";
            var layerName = $"{ConstVariables.BodyRotationRigLayerPrefix}_{axis.AxisName}_{poseLibrary.Guid}";

            var layer = new AnimatorControllerLayer
            {
                name = layerName,
                defaultWeight = 1f,
                stateMachine = new AnimatorStateMachine(),
                blendingMode = AnimatorLayerBlendingMode.Override,
            };
            controller.AddLayer(layer);

            // AddLayer 後の実体は controller 側にあるため、そこから引き直します。
            var layerIndex = controller.layers.Length - 1;
            var actualLayer = controller.layers[layerIndex];

            // ポーズ選択中だけ回転を反映します。未選択時は鎖を無回転（中立）に保ちます。
            var playParam = $"{ConstVariables.OnPlayParamPrefix}_{poseLibrary.Guid}";

            var idleState = actualLayer.stateMachine.AddState($"Idle_{axis.AxisName}");
            idleState.writeDefaultValues = false;
            idleState.motion = BuildAxisClip(axis.AxisName, axis.Axis, 0f, constraintPath);
            actualLayer.stateMachine.defaultState = idleState;

            var state = actualLayer.stateMachine.AddState($"Rotate_{axis.AxisName}");
            // ポーズ側のクリップを消さないよう、Write Defaults は必ず切ります。
            state.writeDefaultValues = false;

            var blendTree = new BlendTree
            {
                name = layerName,
                blendType = BlendTreeType.Simple1D,
                blendParameter = parameter,
                useAutomaticThresholds = false,
            };
            state.motion = blendTree;

            // AnimPosePlay は Float なので、Bool 専用の If/IfNot ではなく
            // Float 用の Greater/Less（しきい値 0.5）で判定します。
            var enter = idleState.MakeTransition(state, false);
            enter.conditions = new[] { new AnimatorCondition { mode = AnimatorConditionMode.Greater, threshold = 0.5f, parameter = playParam } };
            var exit = state.MakeTransition(idleState, false);
            exit.conditions = new[] { new AnimatorCondition { mode = AnimatorConditionMode.Less, threshold = 0.5f, parameter = playParam } };

            var steps = Mathf.Max(2, ConstVariables.BodyRotationSteps);
            for (var index = 0; index < steps; index++)
            {
                var rate = (float)index / (steps - 1);
                // 無回転の位置は軸ごとに違います（X/Z は左端 0%、Y は中央 50%）。
                // 角度は ConstVariables の MinAngle〜MaxAngle をそのまま等分します。
                var angle = axis.AngleAt(rate);
                blendTree.AddChild(BuildAxisClip(axis.AxisName, axis.Axis, angle, constraintPath), rate);
            }
        }

        /// <summary>
        /// 1 軸ぶんの回転だけを書き込んだクリップを作ります。
        ///
        /// 書き込む先は鎖の Transform で、ボーンではありません。
        /// アーマチュアは制約経由で追従するため、ボーンパスは一切変わりません。
        /// </summary>
        static AnimationClip BuildAxisClip(string axisName, Vector3 axis, float angle, string constraintPath)
        {
            var clip = new AnimationClip
            {
                name = $"AnimPoseBodyRotate_{axisName}_{angle:0.##}",
                frameRate = 60f,
                legacy = false,
            };

            var rotation = Quaternion.AngleAxis(angle, axis);
            var path = BindingPath(axisName);

            SetConstant(clip, path, "m_LocalRotation.x", rotation.x);
            SetConstant(clip, path, "m_LocalRotation.y", rotation.y);
            SetConstant(clip, path, "m_LocalRotation.z", rotation.z);
            SetConstant(clip, path, "m_LocalRotation.w", rotation.w);

            AddConstraintEnableCurves(clip, constraintPath);

            return clip;
        }

        /// <summary>
        /// 高さスライダー用のレイヤーを 1 本追加します。
        ///
        /// 動かすのは回転チェーンの外側にある Height の localPosition.y だけです。
        /// チェーンの内側で動かすと、体を回したときに高さの向きまで一緒に回り、
        /// 横倒しの状態でスライダーが横方向の移動になってしまいます。
        ///
        /// 向きはポーズ側の高さスライダーと揃えます（0% が最も高く、100% が最も低い）。
        ///
        /// ポーズが選ばれているかどうか（AnimPosePlay==1）で切り替え、
        /// ポーズ未選択時は Height を 0（中立）に保ちます。
        /// 高さパラメーターは保存しないため、前回の値が別ワールドで
        /// アバターを浮かせたまま表示することはありません。
        /// </summary>
        static void AddHeightLayer(AnimatorController controller, AvatarPoseData poseLibrary, string constraintPath)
        {
            var parameter = $"{ConstVariables.HeightParamPrefix}_{poseLibrary.Guid}";
            var layerName =
                $"{ConstVariables.BodyRotationRigLayerPrefix}_{HeightName}_{poseLibrary.Guid}";

            var layer = new AnimatorControllerLayer
            {
                name = layerName,
                defaultWeight = 1f,
                stateMachine = new AnimatorStateMachine(),
                blendingMode = AnimatorLayerBlendingMode.Override,
            };
            controller.AddLayer(layer);

            // AddLayer 後の実体は controller 側にあるため、そこから引き直します。
            var layerIndex = controller.layers.Length - 1;
            var actualLayer = controller.layers[layerIndex];

            // ポーズ選択中だけ高さを反映します。未選択時は Height を 0 に保ちます。
            var playParam = $"{ConstVariables.OnPlayParamPrefix}_{poseLibrary.Guid}";

            var idleState = actualLayer.stateMachine.AddState("Idle_Height");
            idleState.writeDefaultValues = false;
            idleState.motion = BuildHeightClip(0f, constraintPath);
            actualLayer.stateMachine.defaultState = idleState;

            var state = actualLayer.stateMachine.AddState("Height");
            // ポーズ側のクリップを消さないよう、Write Defaults は必ず切ります。
            state.writeDefaultValues = false;

            var blendTree = new BlendTree
            {
                name = layerName,
                blendType = BlendTreeType.Simple1D,
                blendParameter = parameter,
                useAutomaticThresholds = false,
            };
            state.motion = blendTree;

            // AnimPosePlay は Float なので、Bool 専用の If/IfNot ではなく
            // Float 用の Greater/Less（しきい値 0.5）で判定します。
            var enter = idleState.MakeTransition(state, false);
            enter.conditions = new[] { new AnimatorCondition { mode = AnimatorConditionMode.Greater, threshold = 0.5f, parameter = playParam } };
            var exit = state.MakeTransition(idleState, false);
            exit.conditions = new[] { new AnimatorCondition { mode = AnimatorConditionMode.Less, threshold = 0.5f, parameter = playParam } };

            // ポーズ側の BuildMotionLevel と同じ幅・同じ向きで動かします。
            var range = DynamicVariables.Settings.minMaxHeight;
            blendTree.AddChild(BuildHeightClip(range, constraintPath), 0f);
            blendTree.AddChild(BuildHeightClip(-range, constraintPath), 1f);
        }

        /// <summary>
        /// Height の localPosition.y だけを書き込んだクリップを作ります。
        /// </summary>
        static AnimationClip BuildHeightClip(float level, string constraintPath)
        {
            var clip = new AnimationClip
            {
                name = $"AnimPoseHeight_{level:0.##}",
                frameRate = 60f,
                legacy = false,
            };

            SetConstant(clip, HeightBindingPath, "m_LocalPosition.y", level);

            AddConstraintEnableCurves(clip, constraintPath);

            return clip;
        }

        /// <summary>
        /// 制約の enabled を常時 1 に保つカーブを、リグのクリップへ足します。
        ///
        /// Avatar Optimizer の Trace and Optimize は、
        /// 「enabled がアニメーションされている」コンポーネントの有効/無効を
        /// 書き換えません（FindUnusedObjectsProcessor の ContainsAnimationForFloat 判定）。
        /// カーブが無いと、リグからしか参照されていないと判断された制約が
        /// enabled = false で焼かれ、鎖だけが回って体が付いてこない状態になります。
        /// 見た目からは原因が分からないため、ここで明示的に固定します。
        ///
        /// 値は制約を付けた時点の状態（有効）と同じなので、
        /// 再生結果は変わりません。書き込み先はアーマチュアです。
        /// </summary>
        static void AddConstraintEnableCurves(AnimationClip clip, string constraintPath, float duration = 1f)
        {
            if (string.IsNullOrEmpty(constraintPath))
            {
                return;
            }

            SetConstant(clip, constraintPath, typeof(UnityEngine.Animations.RotationConstraint), "m_Enabled", 1f, duration);
            SetConstant(clip, constraintPath, typeof(UnityEngine.Animations.PositionConstraint), "m_Enabled", 1f, duration);
        }

        /// <summary>
        /// 制約が載っている Transform のバインディングパスを返します。
        /// アーマチュアはアバタールート直下にあるため、名前がそのままパスになります。
        /// 解決できない場合は null（カーブを足さない）を返します。
        /// </summary>
        /// <summary>
        /// Play モード専用のプレビュー補助をアバタールートへ付けます。
        ///
        /// エディターの Play モードでは VRChat の制約が評価されないため、
        /// 鎖を回してもアーマチュアが追従しません。制約と同じ計算を毎フレーム
        /// 手で適用するコンポーネントを足して、傾きと高さを確認できるようにします。
        /// アップロードビルドでは呼ばれないので、配布物には含まれません。
        /// </summary>
        public static void AttachPreviewDriver(GameObject avatarRoot)
        {
            if (avatarRoot == null || !Application.isPlaying)
            {
                return;
            }

            var armature = FindArmatureRoot(avatarRoot);
            var rig = avatarRoot.transform.Find(ConstVariables.BodyRotationRigRootName);
            if (armature == null || rig == null)
            {
                return;
            }

            var source = rig.Find($"{HeightName}/{AxisYName}/{AxisXName}/{AxisZName}");
            if (source == null)
            {
                return;
            }

            var offset = source.Find(OffsetName);
            if (offset == null)
            {
                return;
            }

            var root = avatarRoot.transform;
            var driver = avatarRoot.GetComponent<com.hhotatea.avatar_pose_library.component.APLBodyRotationPreviewDriver>();
            if (driver == null)
            {
                driver = avatarRoot.AddComponent<com.hhotatea.avatar_pose_library.component.APLBodyRotationPreviewDriver>();
            }

            driver.armaturePath = UnityEditor.AnimationUtility.CalculateTransformPath(armature, root);
            driver.sourcePath = UnityEditor.AnimationUtility.CalculateTransformPath(source, root);
            driver.offsetPath = UnityEditor.AnimationUtility.CalculateTransformPath(offset, root);
            var freezeAnchor = root.Find(ConstVariables.AvatarFreezeAnchorName);
            driver.freezeAnchorPath = freezeAnchor != null
                ? UnityEditor.AnimationUtility.CalculateTransformPath(freezeAnchor, root)
                : null;
            driver.rotationOffsetEuler = (Quaternion.Inverse(source.rotation) * armature.rotation).eulerAngles;
        }

        /// <summary>
        /// 制約の m_Enabled を留めるカーブを書く先になる、アーマチュアのパスを返します。
        /// </summary>
        static string ResolveConstraintBindingPath(GameObject avatarRoot)
        {
            if (avatarRoot == null)
            {
                return null;
            }

            var armature = FindArmatureRoot(avatarRoot);
            if (armature == null)
            {
                // カーブが入らないと Avatar Optimizer に制約を無効化され得るため、
                // 黙って続けずに理由を残します。
                Debug.LogWarning(
                    "AvatarPoseLibrary: Could not resolve the armature for the body rotation rig. " +
                    "The constraints are not pinned enabled, so an avatar optimizer may disable them.");
                return null;
            }

            return armature.name;
        }

        static void SetConstant(AnimationClip clip, string path, string property, float value)
        {
            clip.SetCurve(path, typeof(Transform), property, AnimationCurve.Constant(0f, 1f, value));
        }

        /// <summary>
        /// Transform 以外（制約コンポーネントなど）へ定数を書き込みます。
        /// </summary>
        static void SetConstant(AnimationClip clip, string path, Type type, string property, float value, float duration = 1f)
        {
            clip.SetCurve(path, type, property, AnimationCurve.Constant(0f, duration, value));
        }

        /// <summary>
        /// 生成済みのリグを破棄し、アーマチュアに付けた制約を外します。
        /// </summary>
        public static void DestroyRig(GameObject avatarRoot)
        {
            if (avatarRoot == null)
            {
                return;
            }

            var rig = avatarRoot.transform.Find(ConstVariables.BodyRotationRigRootName);
            if (rig == null)
            {
                return;
            }

            // 高さ用の Transform が無い旧形式のリグも外せるよう、
            // 有るときだけ 1 段深く潜ります。
            var leaf = rig.Find(HeightName);
            if (leaf == null)
            {
                leaf = rig;
            }

            foreach (var axisName in AxisOrder)
            {
                leaf = leaf.Find(axisName);
                if (leaf == null)
                {
                    break;
                }
            }

            if (leaf != null)
            {
                var offset = leaf.Find(OffsetName);
                DetachConstraints(avatarRoot, leaf, offset);
                // 旧バージョンがアーマチュアに残した Unity の制約も、ここで一緒に片付けます。
                DetachLegacyUnityConstraints(avatarRoot, leaf, offset);

                // 旧方式（アーマチュアを鎖の配下へ付け替えていた頃）のリグが
                // 残っている場合に備えて、子を元の位置へ戻します。
                // 新しい方式の Offset は鎖の一部なので対象外です。
                for (var i = leaf.childCount - 1; i >= 0; i--)
                {
                    var child = leaf.GetChild(i);
                    if (child.name == OffsetName)
                    {
                        continue;
                    }

                    child.SetParent(avatarRoot.transform, true);
                }
            }
            else
            {
                // 鎖が途中で欠けていると、上の走査では制約にたどり着けません。
                // 参照先を失った制約はアーマチュア側に残り続けるため、ここで外します。
                // 作り直すたびに増えていくのを防ぐのが目的です。
                var armature = FindArmatureRoot(avatarRoot);
                if (armature != null)
                {
                    RemoveDanglingConstraints(armature.gameObject);
                }
            }

            var freezeAnchor = avatarRoot.transform.Find(ConstVariables.AvatarFreezeAnchorName);
            if (freezeAnchor != null)
            {
                DetachConstraints(avatarRoot, freezeAnchor, freezeAnchor);
                DetachLegacyUnityConstraints(avatarRoot, freezeAnchor, freezeAnchor);
                UnityEngine.Object.DestroyImmediate(freezeAnchor.gameObject);
            }

            FreezeLateJoinSyncBuilder.DestroyWorldSyncRig(avatarRoot.transform);

            UnityEngine.Object.DestroyImmediate(rig.gameObject);
        }

        /// <summary>
        /// 参照先が破棄された制約を外します。
        ///
        /// ソースが 1 本も残っていない制約は何も動かせないため、外しても挙動は変わりません。
        /// ソースが生きている制約には触れません。
        /// </summary>
        static void RemoveDanglingConstraints(GameObject target)
        {
            foreach (var constraint in target.GetComponents<VRCRotationConstraint>())
            {
                if (IsDangling(constraint.Sources.Count, i => constraint.Sources[i].SourceTransform))
                {
                    UnityEngine.Object.DestroyImmediate(constraint);
                }
            }

            foreach (var constraint in target.GetComponents<VRCPositionConstraint>())
            {
                if (IsDangling(constraint.Sources.Count, i => constraint.Sources[i].SourceTransform))
                {
                    UnityEngine.Object.DestroyImmediate(constraint);
                }
            }

            // 旧バージョンの Unity の制約も、参照先を失っていれば同じように片付けます。
            foreach (var constraint in target.GetComponents<UnityEngine.Animations.RotationConstraint>())
            {
                if (IsDangling(constraint.sourceCount, i => constraint.GetSource(i).sourceTransform))
                {
                    UnityEngine.Object.DestroyImmediate(constraint);
                }
            }

            foreach (var constraint in target.GetComponents<UnityEngine.Animations.PositionConstraint>())
            {
                if (IsDangling(constraint.sourceCount, i => constraint.GetSource(i).sourceTransform))
                {
                    UnityEngine.Object.DestroyImmediate(constraint);
                }
            }
        }

        static bool IsDangling(int sourceCount, Func<int, Transform> getSource)
        {
            if (sourceCount == 0)
            {
                return false;
            }

            for (var i = 0; i < sourceCount; i++)
            {
                if (getSource(i) != null)
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>
        /// このリグを参照している制約だけを外します。
        /// アバターが元から持っている制約には触れません。
        /// </summary>
        static void DetachConstraints(GameObject avatarRoot, Transform source, Transform offset)
        {
            foreach (var constraint in avatarRoot.GetComponentsInChildren<VRCRotationConstraint>(true))
            {
                if (UsesSource(constraint, source) || (offset != null && UsesSource(constraint, offset)))
                {
                    UnityEngine.Object.DestroyImmediate(constraint);
                }
            }

            foreach (var constraint in avatarRoot.GetComponentsInChildren<VRCPositionConstraint>(true))
            {
                if (UsesSource(constraint, source) || (offset != null && UsesSource(constraint, offset)))
                {
                    UnityEngine.Object.DestroyImmediate(constraint);
                }
            }
        }

        /// <summary>
        /// このリグが使う Unity の制約（RotationConstraint / PositionConstraint）を外します。
        ///
        /// 以前の実装は UnityEngine.Animations.RotationConstraint / PositionConstraint を
        /// アーマチュアに付けていました。これを残したままアップロードすると
        /// PC 以外のプラットフォームで失敗するうえ、参照先の鎖を消すと
        /// 何も動かせない置物がアーマチュアに残り続けます。
        /// アップデート後に一度だけ通る掃除経路として、ここで外します。
        ///
        /// 型を完全修飾しているのは、これが「もう作らない種類」であることを
        /// 読んでいて分かるようにするためです。
        /// </summary>
        static void DetachLegacyUnityConstraints(GameObject avatarRoot, Transform source, Transform offset)
        {
            foreach (var constraint in avatarRoot.GetComponentsInChildren<UnityEngine.Animations.RotationConstraint>(true))
            {
                if (UsesLegacySource(constraint, source) || (offset != null && UsesLegacySource(constraint, offset)))
                {
                    UnityEngine.Object.DestroyImmediate(constraint);
                }
            }

            foreach (var constraint in avatarRoot.GetComponentsInChildren<UnityEngine.Animations.PositionConstraint>(true))
            {
                if (UsesLegacySource(constraint, source) || (offset != null && UsesLegacySource(constraint, offset)))
                {
                    UnityEngine.Object.DestroyImmediate(constraint);
                }
            }
        }

        static bool UsesLegacySource(UnityEngine.Animations.RotationConstraint constraint, Transform source)
        {
            for (var i = 0; i < constraint.sourceCount; i++)
            {
                if (constraint.GetSource(i).sourceTransform == source)
                {
                    return true;
                }
            }

            return false;
        }

        static bool UsesLegacySource(UnityEngine.Animations.PositionConstraint constraint, Transform source)
        {
            for (var i = 0; i < constraint.sourceCount; i++)
            {
                if (constraint.GetSource(i).sourceTransform == source)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// 制約が指定した Transform をソースに使っているかを調べます。
        ///
        /// 回転制約と位置制約は共通の基底クラスを持つため、1 本で両方を扱えます。
        /// </summary>
        static bool UsesSource(VRCConstraintBase constraint, Transform source)
        {
            for (var i = 0; i < constraint.Sources.Count; i++)
            {
                if (constraint.Sources[i].SourceTransform == source)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
