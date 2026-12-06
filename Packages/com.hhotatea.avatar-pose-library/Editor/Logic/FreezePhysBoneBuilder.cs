using System;
using System.Collections.Generic;
using com.hhotatea.avatar_pose_library.model;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using VRC.Dynamics;
using VRC.SDK3.Avatars.Components;
using VRC.SDK3.Dynamics.PhysBone.Components;
using VRC.SDKBase;

namespace com.hhotatea.avatar_pose_library.logic
{
    /// <summary>
    /// NDMF Generating -> Optimizing (post-AAO) フェーズ間へ Avatar Freeze 用 PhysBone 固定設定を受け渡すコンテナ。
    /// </summary>
    public sealed class FreezePhysBoneBuildState
    {
        public struct Entry
        {
            public string Guid;
            public bool UseLateJoinSync;
        }

        public readonly List<Entry> Entries = new List<Entry>();
    }

    /// <summary>
    /// Avatar Freeze 中にすべての VRCPhysBone（髪・スカート・服・耳・尻尾・揺れ物）を
    /// 現在の揺れポーズのまま完全に静止固定するポスト AAO NDMF ビルダー（追加同期パラメーター 0 bit）。
    ///
    /// 【仕組み（VRC.Dynamics.PhysBoneManager 実機挙動に基づく設計）】
    /// ・PreDisable（0.05s）: 先に resetWhenDisabled = false を適用（m_Enabled は変更せず）
    /// ・Frozen: m_Enabled = false, resetWhenDisabled = false ->
    ///   PhysBoneManager.RemoveChains() が ResetTransformsToRestPosition() をスキップするため、
    ///   初期 T ポーズへ戻らず「Freeze を押した瞬間の空中の揺れポーズ」のまま 1:1 完全静止する
    ///   （重力・慣性・風・コライダー干渉・他プレイヤーのグラブも完全に無効化、CPU 負荷 0）。
    /// ・UnfreezeRestore（0.05s）-> Unfrozen: m_Enabled = true へ復帰し元の resetWhenDisabled を復元。
    /// ・既存の FX アニメーターで制御されている PhysBone（衣装トグル等）は別レイヤー
    ///   （defaultWeight = 0, VRCAnimatorLayerControl 制御）へ分離し、Unfrozen 時に元のトグル状態を壊さない。
    /// ・1 つの GameObject に複数 VRCPhysBone が同居する場合はポスト AAO で子ホルダーへ分離して全件を確実に固定。
    /// </summary>
    public static class FreezePhysBoneBuilder
    {
        const float PreDisableDuration = 0.05f;
        const float UnfreezeRestoreDuration = 0.05f;

        struct PhysBoneTarget
        {
            public string Path;
            public Type ComponentType;
            public bool OriginalResetWhenDisabled;
            public bool IsAnimatedByExistingFx;
        }

        public static void ApplyPostOptimize(
            GameObject avatarRoot,
            FreezePhysBoneBuildState state,
            Action<UnityEngine.Object> saveAsset = null)
        {
            if (avatarRoot == null || state == null || state.Entries.Count == 0)
            {
                return;
            }

            var descriptor = avatarRoot.GetComponent<VRCAvatarDescriptor>();
            if (descriptor == null)
            {
                return;
            }

            int fxIndex = -1;
            for (int i = 0; i < descriptor.baseAnimationLayers.Length; i++)
            {
                if (descriptor.baseAnimationLayers[i].type == VRCAvatarDescriptor.AnimLayerType.FX)
                {
                    fxIndex = i;
                    break;
                }
            }

            if (fxIndex < 0)
            {
                return;
            }

            var fxLayer = descriptor.baseAnimationLayers[fxIndex];
            var fxCtrl = fxLayer.animatorController as AnimatorController;
            if (fxCtrl == null)
            {
                return;
            }

            // Never mutate an on-disk project asset directly.
            if (AssetDatabase.Contains(fxCtrl))
            {
                fxCtrl = UnityEngine.Object.Instantiate(fxCtrl);
                fxLayer.animatorController = fxCtrl;
                descriptor.baseAnimationLayers[fxIndex] = fxLayer;
            }

            var animatedPaths = CollectExistingAnimatedPhysBonePaths(fxCtrl);
            SplitDuplicatePhysBones(avatarRoot, animatedPaths);
            var targets = CollectPhysBoneTargets(avatarRoot, animatedPaths);
            if (targets.Count == 0)
            {
                return;
            }

            var staticTargets = new List<PhysBoneTarget>();
            var dynamicTargets = new List<PhysBoneTarget>();
            foreach (var t in targets)
            {
                if (t.IsAnimatedByExistingFx)
                {
                    dynamicTargets.Add(t);
                }
                else
                {
                    staticTargets.Add(t);
                }
            }

            foreach (var entry in state.Entries)
            {
                if (string.IsNullOrEmpty(entry.Guid))
                {
                    continue;
                }

                BuildLayersForEntry(fxCtrl, entry, staticTargets, dynamicTargets, saveAsset);
            }
        }

        static void BuildLayersForEntry(
            AnimatorController fxCtrl,
            FreezePhysBoneBuildState.Entry entry,
            List<PhysBoneTarget> staticTargets,
            List<PhysBoneTarget> dynamicTargets,
            Action<UnityEngine.Object> saveAsset)
        {
            var freezeParam = $"{ConstVariables.AvatarFreezeParamPrefix}_{entry.Guid}";
            if (!HasParameter(fxCtrl, freezeParam))
            {
                return;
            }

            bool hasDynamic = dynamicTargets.Count > 0;
            int mainLayerIndex = fxCtrl.layers.Length;
            int dynLayerIndex = mainLayerIndex + 1;

            var unfrozenClip = BuildStaticClip($"AnimPoseFreezePB_Unfrozen_{entry.Guid}", staticTargets, enabled: true, forceNoReset: false, 1f / 60f);
            var preDisableClip = BuildStaticClip($"AnimPoseFreezePB_PreDisable_{entry.Guid}", staticTargets, enabled: true, forceNoReset: true, PreDisableDuration);
            var frozenClip = BuildStaticClip($"AnimPoseFreezePB_Frozen_{entry.Guid}", staticTargets, enabled: false, forceNoReset: true, 1f / 60f);
            var restoreClip = BuildStaticClip($"AnimPoseFreezePB_Restore_{entry.Guid}", staticTargets, enabled: true, forceNoReset: true, UnfreezeRestoreDuration);

            saveAsset?.Invoke(unfrozenClip);
            saveAsset?.Invoke(preDisableClip);
            saveAsset?.Invoke(frozenClip);
            saveAsset?.Invoke(restoreClip);

            var mainLayer = new AnimatorControllerLayer
            {
                name = $"{ConstVariables.AvatarFreezePhysBoneLayerPrefix}_{entry.Guid}",
                defaultWeight = 1f,
                stateMachine = new AnimatorStateMachine(),
                blendingMode = AnimatorLayerBlendingMode.Override,
            };
            fxCtrl.AddLayer(mainLayer);
            var actualMain = fxCtrl.layers[mainLayerIndex];

            PopulateStateMachine(
                actualMain.stateMachine,
                entry,
                freezeParam,
                unfrozenClip,
                preDisableClip,
                frozenClip,
                restoreClip,
                controlDynLayerIndex: hasDynamic ? dynLayerIndex : -1);

            if (hasDynamic)
            {
                var dynIdleClip = BuildDummyClip($"AnimPoseFreezePBDyn_Idle_{entry.Guid}", 1f / 60f);
                // PreDisable: only clears resetWhenDisabled=0 without forcing m_Enabled=1 (preserves already-disabled outfit PBs)
                var dynPreClip = BuildDynamicClip($"AnimPoseFreezePBDyn_PreDisable_{entry.Guid}", dynamicTargets, disableEnabled: false, PreDisableDuration);
                var dynFrozenClip = BuildDynamicClip($"AnimPoseFreezePBDyn_Frozen_{entry.Guid}", dynamicTargets, disableEnabled: true, 1f / 60f);
                var dynRestoreClip = BuildDummyClip($"AnimPoseFreezePBDyn_Restore_{entry.Guid}", UnfreezeRestoreDuration);

                saveAsset?.Invoke(dynIdleClip);
                saveAsset?.Invoke(dynPreClip);
                saveAsset?.Invoke(dynFrozenClip);
                saveAsset?.Invoke(dynRestoreClip);

                var dynLayer = new AnimatorControllerLayer
                {
                    name = $"{ConstVariables.AvatarFreezePhysBoneLayerPrefix}Dyn_{entry.Guid}",
                    defaultWeight = 0f,
                    stateMachine = new AnimatorStateMachine(),
                    blendingMode = AnimatorLayerBlendingMode.Override,
                };
                fxCtrl.AddLayer(dynLayer);
                var actualDyn = fxCtrl.layers[dynLayerIndex];

                PopulateStateMachine(
                    actualDyn.stateMachine,
                    entry,
                    freezeParam,
                    dynIdleClip,
                    dynPreClip,
                    dynFrozenClip,
                    dynRestoreClip,
                    controlDynLayerIndex: -1);
            }
        }

        static void PopulateStateMachine(
            AnimatorStateMachine sm,
            FreezePhysBoneBuildState.Entry entry,
            string freezeParam,
            AnimationClip unfrozenClip,
            AnimationClip preDisableClip,
            AnimationClip frozenClip,
            AnimationClip restoreClip,
            int controlDynLayerIndex)
        {
            var unfrozen = sm.AddState("Unfrozen");
            unfrozen.writeDefaultValues = false;
            unfrozen.motion = unfrozenClip;
            sm.defaultState = unfrozen;

            var preDisable = sm.AddState("PreDisable");
            preDisable.writeDefaultValues = false;
            preDisable.motion = preDisableClip;

            var frozen = sm.AddState("Frozen");
            frozen.writeDefaultValues = false;
            frozen.motion = frozenClip;

            var restore = sm.AddState("UnfreezeRestore");
            restore.writeDefaultValues = false;
            restore.motion = restoreClip;

            if (controlDynLayerIndex >= 0)
            {
                AttachLayerWeightControl(unfrozen, controlDynLayerIndex, 0f);
                AttachLayerWeightControl(preDisable, controlDynLayerIndex, 1f);
                AttachLayerWeightControl(frozen, controlDynLayerIndex, 1f);
                AttachLayerWeightControl(restore, controlDynLayerIndex, 0f);
            }

            if (entry.UseLateJoinSync)
            {
                var sawUnfrozen = FreezeLateJoinSyncBuilder.SawUnfrozenParam(entry.Guid);
                var readyParam = FreezeLateJoinSyncBuilder.ReadyParam(entry.Guid);

                var lateWait = sm.AddState("LateJoin_Wait");
                lateWait.writeDefaultValues = false;
                lateWait.motion = unfrozenClip;
                if (controlDynLayerIndex >= 0)
                {
                    AttachLayerWeightControl(lateWait, controlDynLayerIndex, 0f);
                }

                var onLocal = unfrozen.MakeTransition(preDisable, false);
                onLocal.conditions = new[]
                {
                    CondBool(freezeParam, true),
                    CondBool("IsLocal", true),
                };

                var onExisting = unfrozen.MakeTransition(preDisable, false);
                onExisting.conditions = new[]
                {
                    CondBool(freezeParam, true),
                    CondBool(sawUnfrozen, true),
                };

                var onLate = unfrozen.MakeTransition(lateWait, false);
                onLate.conditions = new[]
                {
                    CondBool(freezeParam, true),
                    CondBool("IsLocal", false),
                    CondBool(sawUnfrozen, false),
                };

                var lateCancel = lateWait.MakeTransition(unfrozen, false);
                lateCancel.conditions = new[] { CondBool(freezeParam, false) };

                var lateReady = lateWait.MakeTransition(preDisable, false);
                lateReady.conditions = new[] { CondBool(readyParam, true) };
            }
            else
            {
                var enter = unfrozen.MakeTransition(preDisable, false);
                enter.conditions = new[] { CondBool(freezeParam, true) };
            }

            // PreDisable -> UnfreezeRestore (early cancel) or Frozen (after 0.05s once resetWhenDisabled=0 is applied)
            var preCancel = preDisable.MakeTransition(restore, false);
            preCancel.conditions = new[] { CondBool(freezeParam, false) };

            var preDone = preDisable.MakeTransition(frozen, true);
            preDone.exitTime = 1f;

            // Frozen -> UnfreezeRestore
            var exit = frozen.MakeTransition(restore, false);
            exit.conditions = new[] { CondBool(freezeParam, false) };

            // UnfreezeRestore -> PreDisable (rapid re-freeze) or Unfrozen (after 0.05s)
            var restoreRefreeze = restore.MakeTransition(preDisable, false);
            restoreRefreeze.conditions = new[] { CondBool(freezeParam, true) };

            var restoreDone = restore.MakeTransition(unfrozen, true);
            restoreDone.exitTime = 1f;
        }

        /// <summary>
        /// 1 つの GameObject に複数 VRCPhysBone が付いている場合、AnimationClip の m_Enabled が
        /// 最初の 1 つしか制御できない Unity 制約を回避するため、既存 FX でアニメートされていない
        /// 2 つ目以降の VRCPhysBone を子ホルダー GameObject へ安全に分離します。
        /// </summary>
        static void SplitDuplicatePhysBones(GameObject avatarRoot, HashSet<string> animatedPaths)
        {
            var allPbs = avatarRoot.GetComponentsInChildren<VRCPhysBone>(true);
            var byGo = new Dictionary<GameObject, List<VRCPhysBone>>();
            foreach (var pb in allPbs)
            {
                if (pb == null || pb.gameObject.CompareTag("EditorOnly"))
                {
                    continue;
                }
                if (!byGo.TryGetValue(pb.gameObject, out var list))
                {
                    list = new List<VRCPhysBone>();
                    byGo[pb.gameObject] = list;
                }
                list.Add(pb);
            }

            foreach (var kv in byGo)
            {
                var go = kv.Key;
                var list = kv.Value;
                if (list.Count <= 1)
                {
                    continue;
                }

                var path = UnityEditor.AnimationUtility.CalculateTransformPath(go.transform, avatarRoot.transform);
                if (animatedPaths.Contains(path))
                {
                    // Do not restructure a GameObject already referenced by existing FX PhysBone curves.
                    continue;
                }

                for (int i = 1; i < list.Count; i++)
                {
                    var pb = list[i];
                    if (pb == null || !pb.enabled)
                    {
                        continue;
                    }

                    var origRoot = pb.rootTransform != null ? pb.rootTransform : go.transform;
                    var holder = new GameObject($"__APL_PB_{i}");
                    holder.transform.SetParent(go.transform, false);
                    holder.transform.localPosition = Vector3.zero;
                    holder.transform.localRotation = Quaternion.identity;
                    holder.transform.localScale = Vector3.one;

                    UnityEditorInternal.ComponentUtility.CopyComponent(pb);
                    if (UnityEditorInternal.ComponentUtility.PasteComponentAsNew(holder))
                    {
                        var copied = holder.GetComponent<VRCPhysBone>();
                        if (copied != null)
                        {
                            copied.rootTransform = origRoot;
                            // Ensure primary PB on go (and any ancestor PB) ignores this empty holder transform
                            AddIgnoreTransformIfNeeded(list[0], holder.transform);
                            UnityEngine.Object.DestroyImmediate(pb);
                        }
                        else
                        {
                            UnityEngine.Object.DestroyImmediate(holder);
                        }
                    }
                    else
                    {
                        UnityEngine.Object.DestroyImmediate(holder);
                    }
                }
            }
        }

        static void AddIgnoreTransformIfNeeded(VRCPhysBone pb, Transform ignoreT)
        {
            if (pb == null || ignoreT == null)
            {
                return;
            }
            if (pb.ignoreTransforms == null)
            {
                pb.ignoreTransforms = new List<Transform>();
            }
            if (!pb.ignoreTransforms.Contains(ignoreT))
            {
                pb.ignoreTransforms.Add(ignoreT);
            }
        }

        static List<PhysBoneTarget> CollectPhysBoneTargets(GameObject avatarRoot, HashSet<string> animatedPaths)
        {
            var targets = new List<PhysBoneTarget>();
            var seenPaths = new HashSet<string>();
            var allPbs = avatarRoot.GetComponentsInChildren<VRCPhysBone>(true);

            foreach (var pb in allPbs)
            {
                if (pb == null || pb.gameObject.CompareTag("EditorOnly"))
                {
                    continue;
                }

                var path = UnityEditor.AnimationUtility.CalculateTransformPath(pb.transform, avatarRoot.transform);
                if (!seenPaths.Add(path))
                {
                    continue;
                }

                bool isAnimated = animatedPaths.Contains(path);
                // Permanently disabled static PhysBones do not need freezing and must never be turned ON.
                if (!pb.enabled && !isAnimated)
                {
                    continue;
                }

                targets.Add(new PhysBoneTarget
                {
                    Path = path,
                    ComponentType = pb.GetType(),
                    OriginalResetWhenDisabled = pb.resetWhenDisabled,
                    IsAnimatedByExistingFx = isAnimated,
                });
            }

            return targets;
        }

        static AnimationClip BuildStaticClip(
            string name,
            List<PhysBoneTarget> targets,
            bool enabled,
            bool forceNoReset,
            float duration)
        {
            var clip = new AnimationClip
            {
                name = name,
                frameRate = 60f,
                legacy = false,
            };

            var enCurve = AnimationCurve.Constant(0f, duration, enabled ? 1f : 0f);
            var zeroCurve = AnimationCurve.Constant(0f, duration, 0f);
            var oneCurve = AnimationCurve.Constant(0f, duration, 1f);

            foreach (var t in targets)
            {
                clip.SetCurve(t.Path, t.ComponentType, "m_Enabled", enCurve);
                if (t.OriginalResetWhenDisabled || forceNoReset)
                {
                    bool resetVal = !forceNoReset && t.OriginalResetWhenDisabled;
                    clip.SetCurve(t.Path, t.ComponentType, "resetWhenDisabled", resetVal ? oneCurve : zeroCurve);
                }
            }

            if (targets.Count == 0)
            {
                clip.SetCurve("__APL_PBDummy__", typeof(Transform), "m_LocalPosition.x", zeroCurve);
            }

            return clip;
        }

        static AnimationClip BuildDynamicClip(
            string name,
            List<PhysBoneTarget> targets,
            bool disableEnabled,
            float duration)
        {
            var clip = new AnimationClip
            {
                name = name,
                frameRate = 60f,
                legacy = false,
            };

            var zeroCurve = AnimationCurve.Constant(0f, duration, 0f);
            foreach (var t in targets)
            {
                clip.SetCurve(t.Path, t.ComponentType, "resetWhenDisabled", zeroCurve);
                if (disableEnabled)
                {
                    clip.SetCurve(t.Path, t.ComponentType, "m_Enabled", zeroCurve);
                }
            }

            if (targets.Count == 0)
            {
                clip.SetCurve("__APL_PBDummy__", typeof(Transform), "m_LocalPosition.x", zeroCurve);
            }

            return clip;
        }

        static AnimationClip BuildDummyClip(string name, float duration)
        {
            var clip = new AnimationClip
            {
                name = name,
                frameRate = 60f,
                legacy = false,
            };
            clip.SetCurve("__APL_PBDummy__", typeof(Transform), "m_LocalPosition.x", AnimationCurve.Constant(0f, duration, 0f));
            return clip;
        }

        static HashSet<string> CollectExistingAnimatedPhysBonePaths(AnimatorController controller)
        {
            var result = new HashSet<string>();
            if (controller == null)
            {
                return result;
            }

            var visited = new HashSet<Motion>();
            foreach (var layer in controller.layers)
            {
                if (layer?.stateMachine != null)
                {
                    CollectFromStateMachine(layer.stateMachine, visited, result);
                }
            }
            return result;
        }

        static void CollectFromStateMachine(AnimatorStateMachine sm, HashSet<Motion> visited, HashSet<string> result)
        {
            foreach (var cs in sm.states)
            {
                CollectFromMotion(cs.state?.motion, visited, result);
            }
            foreach (var sub in sm.stateMachines)
            {
                if (sub.stateMachine != null)
                {
                    CollectFromStateMachine(sub.stateMachine, visited, result);
                }
            }
        }

        static void CollectFromMotion(Motion motion, HashSet<Motion> visited, HashSet<string> result)
        {
            if (motion == null || !visited.Add(motion))
            {
                return;
            }

            if (motion is AnimationClip clip)
            {
                foreach (var b in UnityEditor.AnimationUtility.GetCurveBindings(clip))
                {
                    if (b.type != null && typeof(VRCPhysBoneBase).IsAssignableFrom(b.type) &&
                        (b.propertyName == "m_Enabled" || b.propertyName == "resetWhenDisabled"))
                    {
                        result.Add(b.path);
                    }
                }
            }
            else if (motion is BlendTree bt)
            {
                foreach (var child in bt.children)
                {
                    CollectFromMotion(child.motion, visited, result);
                }
            }
        }

        static void AttachLayerWeightControl(AnimatorState state, int layerIndex, float goalWeight)
        {
            var ctrl = state.AddSafeStateMachineBehaviour<VRCAnimatorLayerControl>();
            ctrl.playable = VRC_AnimatorLayerControl.BlendableLayer.FX;
            ctrl.layer = layerIndex;
            ctrl.goalWeight = goalWeight;
            ctrl.blendDuration = 0f;
        }

        static bool HasParameter(AnimatorController controller, string paramName)
        {
            foreach (var p in controller.parameters)
            {
                if (p.name == paramName)
                {
                    return true;
                }
            }
            return false;
        }

        static AnimatorCondition CondBool(string param, bool expected)
        {
            return new AnimatorCondition
            {
                mode = expected ? AnimatorConditionMode.If : AnimatorConditionMode.IfNot,
                parameter = param,
            };
        }
    }
}
