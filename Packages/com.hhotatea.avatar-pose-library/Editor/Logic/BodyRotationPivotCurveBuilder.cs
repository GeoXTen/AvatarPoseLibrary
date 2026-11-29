using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using com.hhotatea.avatar_pose_library.model;

namespace com.hhotatea.avatar_pose_library.logic
{
    /// <summary>
    /// 姿势切换时，把「身体旋转的支点」搬到该姿势下 Hips 的实际位置。
    ///
    /// 【为什么必须同时写两条曲线】
    /// 只把 rigRoot 平移到新支点是不够的：Offset 是 rigRoot 的后代，
    /// PositionConstraint 会把 Armature 一起拖走，于是整个人会二次下沉
    /// （之前 LateUpdate 版「陷进地面很深」就是这个原因）。
    ///
    /// 设（全部在 avatarRoot 的局部空间里计算）：
    ///   A0 = 建 rig 时 Armature 的世界位置（= 无旋转时 Offset 的世界位置）
    ///   C0 = 建 rig 时的旋转中心（= 站立 Hips）
    ///   H1 = 播放某姿势后 Hips 的位置（采样得到）
    ///
    /// 旋转链无旋转时满足：Armature = C + Offset.localPosition
    /// 因此只要取
    ///   C       = H1
    ///   Offset  = A0 - H1
    /// 就有 Armature = A0（人不动、不下沉），且旋转中心 C 正好落在当前腰上。
    /// 旋转时 Armature = H1 + R * (A0 - H1)，即绕当前腰做刚体旋转，
    /// 而不是绕站立腰高那个空中点画大弧。
    ///
    /// 【为什么能兼容 X/Y/Z 旋转】
    /// Offset 位于旋转链内侧，它的 localPosition 是固定向量，R 只作用在它上面，
    /// 所以每姿势一个静态单帧 clip 就够，不需要 Steps^3 组合。
    ///
    /// 【为什么用 Flag 参数】
    /// AnimationLayerBuilder.AddParamLayer 的 Reserve 状态会用 ParameterDriver
    /// 写 AnimPoseFlag_{guid}_{i}，Locomotion 层也用同一组条件。用它做条件，
    /// pivot 层与姿势状态机严格同步，Variation 模式下同样有效。
    /// </summary>
    public static class BodyRotationPivotCurveBuilder
    {
        const string OffsetName = "Offset";
        const string HeightName = "Height";

        /// <summary>
        /// 在 BodyRotationRigBuilder.BuildAnimator(poseLibrary, avatarRoot) 的
        /// AddLayers(...) 之后、return controller 之前调用一行即可。
        /// </summary>
        public static void AddPivotLayer(
            AnimatorController controller,
            AvatarPoseData poseLibrary,
            GameObject avatarRoot)
        {
            if (controller == null || poseLibrary == null || avatarRoot == null)
            {
                return;
            }

            // 没有身体旋转时不存在「绕当前腰转」的需求。
            if (!poseLibrary.UseBodyRotationParam)
            {
                return;
            }

            var root = avatarRoot.transform;
            var rig = root.Find(ConstVariables.BodyRotationRigRootName);
            if (rig == null)
            {
                // EnsureRig 失败（没找到 Armature / Hips）时不要生成空层。
                return;
            }

            // 用 Builder 的 public BindingPath 保证轴顺序与官方一致，
            // 避免这里硬编码 "Y/X/Z" 后在上游改名时失配。
            var zPath = BodyRotationRigBuilder.BindingPath(BodyRotationRigBuilder.AxisZName);
            var offsetPath = zPath + "/" + OffsetName;

            var z = root.Find(zPath);
            var offset = z != null ? z.Find(OffsetName) : null;
            var heightNode = rig.Find(HeightName);
            if (z == null || offset == null || heightNode == null)
            {
                Debug.LogWarning(
                    "AvatarPoseLibrary: The body rotation rig is incomplete, so the pivot layer was skipped.");
                return;
            }

            var animator = avatarRoot.GetComponent<Animator>();
            if (animator == null || !animator.isHuman)
            {
                return;
            }

            var hips = animator.GetBoneTransform(HumanBodyBones.Hips);
            var armature = FindArmatureRoot(root, hips);
            if (hips == null || armature == null)
            {
                return;
            }

            // ---- 采样前的基准（全在 avatarRoot 局部空间） ----
            // 用 rig 自身的结构反推，不依赖场景当前是否停在某个姿势上。
            var rigLocalBase = rig.localPosition;
            var offsetLocalBase = offset.localPosition;
            var a0Local = root.InverseTransformPoint(offset.position);   // = Armature 位置
            var heightOffsetLocal = heightNode.localPosition;            // 中立时通常为 0

            var constraintPath = AnimationUtility.CalculateTransformPath(armature, root);

            // Axis 节点若在编辑预览里残留旋转，会让 InverseTransformVector 偏掉。
            // 采样前统一归零，算完恢复。
            var axisNodes = new[] { z, z.parent, z.parent.parent };
            var axisRotations = axisNodes.Select(node => node != null ? node.localRotation : Quaternion.identity).ToArray();
            foreach (var node in axisNodes)
            {
                if (node != null) node.localRotation = Quaternion.identity;
            }

            var sampledCount = 0;
            var failedCount = 0;
            var cache = new Dictionary<AnimationClip, Vector3>();

            var entries = new List<PivotEntry>();
            try
            {
                foreach (var category in poseLibrary.categories ?? Enumerable.Empty<PoseCategory>())
                {
                    if (category == null) continue;
                    foreach (var pose in category.poses ?? Enumerable.Empty<PoseEntry>())
                    {
                        if (pose == null) continue;

                        Vector3 h1Local;
                        if (!TryResolveHipsLocal(
                                avatarRoot, root, hips, armature, pose, cache, out h1Local))
                        {
                            failedCount++;
                            // 采样失败就退回建 rig 时的中立支点，保证状态机仍有对应状态。
                            h1Local = rigLocalBase + heightOffsetLocal;
                        }
                        else
                        {
                            sampledCount++;
                        }

                        // C_local = rig.localPosition + Height.localPosition = H1
                        var newRigLocal = h1Local - heightOffsetLocal;

                        // Offset.localPosition = A0 - H1（世界向量 -> Z 节点局部向量）
                        var deltaLocal = a0Local - h1Local;
                        var deltaWorld = root.TransformVector(deltaLocal);
                        var newOffsetLocal = z.InverseTransformVector(deltaWorld);

                        entries.Add(new PivotEntry
                        {
                            pose = pose,
                            rigLocal = newRigLocal,
                            offsetLocal = newOffsetLocal,
                        });
                    }
                }
            }
            finally
            {
                for (var i = 0; i < axisNodes.Length; i++)
                {
                    if (axisNodes[i] != null) axisNodes[i].localRotation = axisRotations[i];
                }
            }

            if (sampledCount == 0)
            {
                Debug.LogWarning(
                    "AvatarPoseLibrary: No pose clip could be sampled for the pivot layer, so it was skipped.");
                return;
            }

            var guid = poseLibrary.Guid;
            var playParam = $"{ConstVariables.OnPlayParamPrefix}_{guid}";

            // Flag 参数由 ParameterBuilder 注册，但旋转专用 controller 里没有声明，
            // 条件引用未声明参数运行时不会触发，这里补上。
            for (var i = 0; i < ConstVariables.PoseFlagCount; i++)
            {
                EnsureIntParameter(controller, $"{ConstVariables.FlagParamPrefix}_{guid}_{i}");
            }

            var neutralClip = MakeClip(
                "AnimPoseBodyRotatePivot_Neutral",
                rigLocalBase, offsetLocalBase,
                constraintPath);

            var layer = new AnimatorControllerLayer
            {
                name = $"{ConstVariables.BodyRotationRigLayerPrefix}_Pivot_{guid}",
                defaultWeight = 1f,
                stateMachine = new AnimatorStateMachine(),
                blendingMode = AnimatorLayerBlendingMode.Override,
            };
            controller.AddLayer(layer);

            // AddLayer 后的实体在 controller 侧，照官方写法重新取回。
            var sm = controller.layers[controller.layers.Length - 1].stateMachine;

            var defaultState = sm.AddState("Default_Pivot");
            defaultState.writeDefaultValues = false;   // 必须 false，否则退出姿势时会被 WD 清回 0
            defaultState.motion = neutralClip;
            sm.defaultState = defaultState;

            // 未播放姿势时回到中立支点。
            var toDefault = sm.AddAnyStateTransition(defaultState);
            ConfigureInstant(toDefault);
            toDefault.conditions = new[]
            {
                new AnimatorCondition
                {
                    mode = AnimatorConditionMode.Less,
                    threshold = 0.5f,
                    parameter = playParam,
                },
            };

            foreach (var entry in entries)
            {
                var clip = MakeClip(
                    $"AnimPoseBodyRotatePivot_{entry.pose.Index}",
                    entry.rigLocal, entry.offsetLocal,
                    constraintPath);

                var state = sm.AddState("Pivot_" + entry.pose.Index);
                state.writeDefaultValues = false;
                state.motion = clip;

                var flags = entry.pose.GetAnimatorFlag();
                var conditions = new List<AnimatorCondition>(flags.Length + 1);
                for (var i = 0; i < flags.Length; i++)
                {
                    conditions.Add(new AnimatorCondition
                    {
                        mode = AnimatorConditionMode.Equals,
                        threshold = flags[i],
                        parameter = $"{ConstVariables.FlagParamPrefix}_{guid}_{i}",
                    });
                }
                conditions.Add(new AnimatorCondition
                {
                    mode = AnimatorConditionMode.Greater,
                    threshold = 0.5f,
                    parameter = playParam,
                });

                var toPose = sm.AddAnyStateTransition(state);
                ConfigureInstant(toPose);
                toPose.conditions = conditions.ToArray();
            }

            Debug.Log(
                $"AvatarPoseLibrary: Built the pivot layer for {sampledCount} pose(s)" +
                (failedCount > 0 ? $" ({failedCount} clip(s) fell back to neutral)." : "."));
        }

        struct PivotEntry
        {
            public PoseEntry pose;
            public Vector3 rigLocal;
            public Vector3 offsetLocal;
        }

        static void ConfigureInstant(AnimatorStateTransition transition)
        {
            transition.canTransitionToSelf = false;
            transition.hasExitTime = false;
            transition.hasFixedDuration = true;
            transition.duration = 0f;
            transition.exitTime = 0f;
        }

        static void EnsureIntParameter(AnimatorController controller, string name)
        {
            if (controller.parameters.Any(p => p.name == name))
            {
                return;
            }
            controller.AddParameter(name, AnimatorControllerParameterType.Int);
        }

        static AnimationClip MakeClip(
            string name,
            Vector3 rigLocal,
            Vector3 offsetLocal,
            string constraintPath)
        {
            var clip = new AnimationClip
            {
                name = name,
                frameRate = 60f,
                legacy = false,
            };

            var rigPath = ConstVariables.BodyRotationRigRootName;
            var offsetPath = BodyRotationRigBuilder.BindingPath(BodyRotationRigBuilder.AxisZName)
                             + "/" + OffsetName;

            SetVector3(clip, rigPath, rigLocal);
            SetVector3(clip, offsetPath, offsetLocal);

            // 与 BuildAxisClip / BuildHeightClip 一致：把约束的 enabled 钉在 1，
            // 免得 Avatar Optimizer 把只被 rig 引用的约束优化成 disabled。
            if (!string.IsNullOrEmpty(constraintPath))
            {
                clip.SetCurve(constraintPath, typeof(UnityEngine.Animations.RotationConstraint),
                    "m_Enabled", AnimationCurve.Constant(0f, 1f, 1f));
                clip.SetCurve(constraintPath, typeof(UnityEngine.Animations.PositionConstraint),
                    "m_Enabled", AnimationCurve.Constant(0f, 1f, 1f));
            }

            return clip;
        }

        static void SetVector3(AnimationClip clip, string path, Vector3 value)
        {
            clip.SetCurve(path, typeof(Transform), "m_LocalPosition.x",
                AnimationCurve.Constant(0f, 1f, value.x));
            clip.SetCurve(path, typeof(Transform), "m_LocalPosition.y",
                AnimationCurve.Constant(0f, 1f, value.y));
            clip.SetCurve(path, typeof(Transform), "m_LocalPosition.z",
                AnimationCurve.Constant(0f, 1f, value.z));
        }

        /// <summary>
        /// 采样某个姿势第 0 帧的 Hips，返回 avatarRoot 局部坐标。
        /// 采样期间临时禁用 Armature 上的约束，否则 PositionConstraint 会把
        /// Armature 锁回 Offset，形成「支点动 -> 人动 -> Hips 又动」的反馈。
        /// </summary>
        static bool TryResolveHipsLocal(
            GameObject avatarRoot,
            Transform root,
            Transform hips,
            Transform armature,
            PoseEntry pose,
            Dictionary<AnimationClip, Vector3> cache,
            out Vector3 hipsLocal)
        {
            hipsLocal = Vector3.zero;

            var clip = MotionBuilder.SafeAnimation(
                pose.animationClip, pose.beforeAnimationClip, pose.afterAnimationClip);
            if (clip == null || AnimationUtility.GetCurveBindings(clip).Length == 0)
            {
                return false;
            }

            if (cache.TryGetValue(clip, out hipsLocal))
            {
                return true;
            }

            // Unity / VRC 两种约束都临时关掉，只关采样这一下。
            var toggled = new List<MonoBehaviour>();
            foreach (var mb in armature.GetComponents<MonoBehaviour>())
            {
                if (mb == null) continue;
                if (mb.GetType().Name.IndexOf("Constraint", StringComparison.OrdinalIgnoreCase) < 0) continue;
                if (!mb.enabled) continue;
                mb.enabled = false;
                toggled.Add(mb);
            }

            var startedHere = !AnimationMode.InAnimationMode();
            if (startedHere) AnimationMode.StartAnimationMode();

            try
            {
                AnimationMode.BeginSampling();
                try
                {
                    // 静态姿势取第 0 帧；有位移的动画也按第 0 帧近似。
                    AnimationMode.SampleAnimationClip(avatarRoot, clip, 0f);
                    hipsLocal = root.InverseTransformPoint(hips.position);
                }
                finally
                {
                    AnimationMode.EndSampling();
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning(
                    $"AvatarPoseLibrary: Failed to sample '{clip.name}' for the pivot layer: {e.Message}");
                return false;
            }
            finally
            {
                if (startedHere && AnimationMode.InAnimationMode())
                {
                    AnimationMode.StopAnimationMode();
                }
                foreach (var mb in toggled)
                {
                    if (mb != null) mb.enabled = true;
                }
            }

            cache[clip] = hipsLocal;
            return true;
        }

        static Transform FindArmatureRoot(Transform root, Transform hips)
        {
            if (hips == null) return null;
            var current = hips;
            while (current.parent != null && current.parent != root)
            {
                current = current.parent;
            }
            return current.parent == root ? current : null;
        }
    }
}