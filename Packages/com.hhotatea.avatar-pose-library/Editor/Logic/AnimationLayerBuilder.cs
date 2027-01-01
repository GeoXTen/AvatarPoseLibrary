using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor.Animations;
using UnityEngine;
using VRC.SDKBase;
using VRC.SDK3.Avatars.Components;
using com.hhotatea.avatar_pose_library.editor;
using com.hhotatea.avatar_pose_library.model;

namespace com.hhotatea.avatar_pose_library.logic
{
    public class AnimationLayerBuilder
    {
        bool writeDefault_;
        AvatarPoseData poseLibrary_;

        public AnimationLayerBuilder(bool writeDefault, AvatarPoseData poseLibrary)
        {
            writeDefault_ = writeDefault;
            poseLibrary_ = poseLibrary;
        }

        public AnimatorControllerLayer ResetLayer(string param, AvatarPoseData poseLibrary)
        {
            // レイヤー作成
            AnimatorControllerLayer layer = new AnimatorControllerLayer
            {
                name = param,
                defaultWeight = 0f,
                stateMachine = new AnimatorStateMachine(),
                blendingMode = AnimatorLayerBlendingMode.Override,
            };

            // ステートの初期化
            var defaultState = layer.stateMachine.AddState("Default");
            defaultState.writeDefaultValues = writeDefault_;
            defaultState.motion = MotionBuilder.FrameAnimation;

            var resetState = layer.stateMachine.AddState("Reset");
            resetState.writeDefaultValues = writeDefault_;
            resetState.motion = MotionBuilder.FrameAnimation;

            var paramReset = resetState.AddSafeParameterDriver();
            foreach (var parameter in poseLibrary.Parameters)
            {
                paramReset.parameters.Add(new VRC_AvatarParameterDriver.Parameter
                {
                    type = VRC_AvatarParameterDriver.ChangeType.Set,
                    name = parameter,
                    value = 0,
                });
            }
            if (poseLibrary.enableTrackingParam && poseLibrary.enableFxAnimator)
            {
                SetTrackingFlag(paramReset, ConstVariables.TrackingReadyParamPrefix, poseLibrary.Guid, false);
                SetTrackingFlag(paramReset, ConstVariables.TrackingActiveParamPrefix, poseLibrary.Guid, false);
            }
            foreach (var parameter in new String[] {
                    ConstVariables.OnPlayParamPrefix,
                    ConstVariables.HeadParamPrefix,
                    ConstVariables.ArmParamPrefix,
                    ConstVariables.FootParamPrefix,
                    ConstVariables.FingerParamPrefix,
                    ConstVariables.BaseParamPrefix,
                    ConstVariables.MirrorParamPrefix,
                    ConstVariables.ActionParamPrefix,
                    ConstVariables.FaceParamPrefix,
                })
            {
                paramReset.parameters.Add(new VRC_AvatarParameterDriver.Parameter
                {
                    type = VRC_AvatarParameterDriver.ChangeType.Set,
                    name = $"{parameter}_{poseLibrary.Guid}",
                    value = 0,
                });
            }
            paramReset.parameters.Add(new VRC_AvatarParameterDriver.Parameter
            {
                type = VRC_AvatarParameterDriver.ChangeType.Set,
                name = $"{ConstVariables.MirrorCycleOffsetParamPrefix}_{poseLibrary.Guid}",
                value = 0,
            });
            paramReset.parameters.Add(new VRC_AvatarParameterDriver.Parameter
            {
                type = VRC_AvatarParameterDriver.ChangeType.Set,
                name = $"{ConstVariables.PoseSpaceParamPrefix}_{poseLibrary.Guid}",
                value = 0,
            });
            foreach (var parameter in new String[] {
                    ConstVariables.SpeedParamPrefix,
                        ConstVariables.HeightParamPrefix,
                })
            {
                paramReset.parameters.Add(new VRC_AvatarParameterDriver.Parameter
                {
                    type = VRC_AvatarParameterDriver.ChangeType.Set,
                    name = $"{parameter}_{poseLibrary.Guid}",
                    value = 0.5f,
                });
            }
            if (poseLibrary.UseBodyRotationParam)
            {
                // 回転ラジアルも無回転に戻します（X/Z は左端 = 0 度、Y は中央 = 0 度）。
                // 戻さない場合、リセット後も最後に選んだ傾きが残ります。
                foreach (var axis in ConstVariables.BodyRotationAxes)
                {
                    paramReset.parameters.Add(new VRC_AvatarParameterDriver.Parameter
                    {
                        type = VRC_AvatarParameterDriver.ChangeType.Set,
                        name = $"{axis.ParameterPrefix}_{poseLibrary.Guid}",
                        value = axis.NeutralValue,
                    });
                }
            }
            if (poseLibrary.UseAvatarFreeze)
            {
                paramReset.parameters.Add(new VRC_AvatarParameterDriver.Parameter
                {
                    type = VRC_AvatarParameterDriver.ChangeType.Set,
                    name = $"{ConstVariables.AvatarFreezeParamPrefix}_{poseLibrary.Guid}",
                    value = 0f,
                });
            }
            paramReset.parameters.Add(new VRC_AvatarParameterDriver.Parameter
            {
                type = VRC_AvatarParameterDriver.ChangeType.Set,
                name = $"{ConstVariables.AudioParamPrefix}_{poseLibrary.Guid}",
                value = 1f,
            });
            foreach (var varParam in poseLibrary.VariationParameters)
            {
                paramReset.parameters.Add(new VRC_AvatarParameterDriver.Parameter
                {
                    type = VRC_AvatarParameterDriver.ChangeType.Set,
                    name = varParam,
                    value = 0f,
                });
            }
            paramReset.parameters.Add(new VRC_AvatarParameterDriver.Parameter
            {
                type = VRC_AvatarParameterDriver.ChangeType.Set,
                name = param,
                value = 0,
            });

            for (int i = 0; i < ConstVariables.PoseFlagCount; i++)
            {
                paramReset.parameters.Add(new VRC_AvatarParameterDriver.Parameter
                {
                    type = VRC_AvatarParameterDriver.ChangeType.Set,
                    name = $"{ConstVariables.FlagParamPrefix}_{poseLibrary.Guid}_{i}",
                    value = 0,
                });
            }

            var action = resetState.AddSafeStateMachineBehaviour<VRCPlayableLayerControl>();
            action.layer = VRC_PlayableLayerControl.BlendableLayer.Action;
            action.goalWeight = 0f;
            action.blendDuration = PoseTransitionDuration;

            var gesture = resetState.AddSafeStateMachineBehaviour<VRCPlayableLayerControl>();
            gesture.layer = VRC_PlayableLayerControl.BlendableLayer.Gesture;
            gesture.goalWeight = 1f;

            // 遷移の設定
            var resetTransition = defaultState.MakeTransition(resetState, true);
            resetTransition.conditions = new AnimatorCondition[] {
                new AnimatorCondition {
                mode = AnimatorConditionMode.If,
                parameter = param,
                }
            };

            var defaultTransition = resetState.MakeTransition(defaultState, true);

            return layer;
        }

        /// <summary>
        /// 回転ラジアルだけを無回転へ戻すレイヤーを作成します。
        /// ポーズの選択や他の設定は維持したまま、X/Y/Z の傾きだけをリセットします。
        /// </summary>
        public AnimatorControllerLayer BodyRotationResetLayer(string param, AvatarPoseData poseLibrary)
        {
            // レイヤー作成
            AnimatorControllerLayer layer = new AnimatorControllerLayer
            {
                name = param,
                defaultWeight = 0f,
                stateMachine = new AnimatorStateMachine(),
                blendingMode = AnimatorLayerBlendingMode.Override,
            };

            // ステートの初期化
            var defaultState = layer.stateMachine.AddState("Default");
            defaultState.writeDefaultValues = writeDefault_;
            defaultState.motion = MotionBuilder.FrameAnimation;

            var resetState = layer.stateMachine.AddState("Reset");
            resetState.writeDefaultValues = writeDefault_;
            resetState.motion = MotionBuilder.FrameAnimation;

            var paramReset = resetState.AddSafeParameterDriver();
            foreach (var axis in ConstVariables.BodyRotationAxes)
            {
                paramReset.parameters.Add(new VRC_AvatarParameterDriver.Parameter
                {
                    type = VRC_AvatarParameterDriver.ChangeType.Set,
                    name = $"{axis.ParameterPrefix}_{poseLibrary.Guid}",
                    value = axis.NeutralValue,
                });
            }

            // トリガー自身も戻し、メニューのトグルが押されたままにならないようにします。
            paramReset.parameters.Add(new VRC_AvatarParameterDriver.Parameter
            {
                type = VRC_AvatarParameterDriver.ChangeType.Set,
                name = param,
                value = 0,
            });

            // 遷移の設定
            var resetTransition = defaultState.MakeTransition(resetState, true);
            resetTransition.conditions = new AnimatorCondition[] {
                new AnimatorCondition {
                mode = AnimatorConditionMode.If,
                parameter = param,
                }
            };

            resetState.MakeTransition(defaultState, true);

            return layer;
        }

        // ラジアル中央（無回転）付近とみなす許容幅。
        const float RotationEpsilon = 0.002f;

        /// <summary>
        /// 回転ラジアルが無回転から外れている間だけ IK を切り、クリップ側の姿勢をそのまま表示します。
        ///
        /// 傾きをアニメーションで与えても、VRChat の IK は頭・手足のトラッキング位置に合わせて
        /// 脊柱と脚を解き直します。そのためヨーが 90 度を超えたあたりで解が反転し、体が一瞬
        /// 別の向きへ飛んでから戻る（スナップする）ように見えます。角度を制限しても、この競合は
        /// 無くなりません。回転中だけ IK を切ることで、クリップ側の姿勢をそのまま出します。
        /// </summary>
        public AnimatorControllerLayer BodyRotationTrackingLayer(string param, AvatarPoseData poseLibrary)
        {
            // レイヤー作成
            AnimatorControllerLayer layer = new AnimatorControllerLayer
            {
                name = param,
                defaultWeight = 0f,
                stateMachine = new AnimatorStateMachine(),
                blendingMode = AnimatorLayerBlendingMode.Override,
            };

            // ステートの初期化
            var neutralState = layer.stateMachine.AddState("Neutral");
            neutralState.writeDefaultValues = writeDefault_;
            neutralState.motion = MotionBuilder.NoneAnimation;

            var rotatedState = layer.stateMachine.AddState("Rotated");
            rotatedState.writeDefaultValues = writeDefault_;
            rotatedState.motion = MotionBuilder.NoneAnimation;

            // 回転中は姿勢をクリップに任せます（IK を切る）。
            // 無回転側には何も置かず、ユーザーがメニューで設定したトラッキングを尊重します。
            var tracking = rotatedState.AddSafeStateMachineBehaviour<VRCAnimatorTrackingControl>();
            tracking.trackingHip = VRC_AnimatorTrackingControl.TrackingType.Animation;
            tracking.trackingLeftFoot = VRC_AnimatorTrackingControl.TrackingType.Animation;
            tracking.trackingRightFoot = VRC_AnimatorTrackingControl.TrackingType.Animation;
            tracking.trackingLeftHand = VRC_AnimatorTrackingControl.TrackingType.Animation;
            tracking.trackingRightHand = VRC_AnimatorTrackingControl.TrackingType.Animation;
            tracking.trackingHead = VRC_AnimatorTrackingControl.TrackingType.Animation;

            // 無回転の値は軸ごとに違います（X/Z は 0、Y は 0.5）。
            var rotationAxes = ConstVariables.BodyRotationAxes;

            // 無回転から外れたら IK を切ります。軸ごとに、無回転から離れる向きの遷移を張ります。
            // パラメーターは 0..1 なので、無回転が端にある軸（X/Z は左端）は片側だけになります。
            foreach (var axis in rotationAxes)
            {
                var parameter = $"{axis.ParameterPrefix}_{poseLibrary.Guid}";
                var neutral = axis.NeutralValue;
                if (neutral + RotationEpsilon < 1f)
                {
                    AddRotationCondition(neutralState, rotatedState, parameter,
                        AnimatorConditionMode.Greater, neutral + RotationEpsilon);
                }

                if (neutral - RotationEpsilon > 0f)
                {
                    AddRotationCondition(neutralState, rotatedState, parameter,
                        AnimatorConditionMode.Less, neutral - RotationEpsilon);
                }
            }

            // 3軸すべてが無回転へ戻ったときだけ IK を戻します。
            // 1軸でも傾いている間に戻すと、また競合してスナップします。
            var backTransition = rotatedState.MakeTransition(neutralState, false);
            backTransition.conditions = rotationAxes
                .SelectMany(axis => NeutralConditions(axis, poseLibrary.Guid))
                .ToArray();

            return layer;
        }

        static void AddRotationCondition(
            AnimatorState from, AnimatorState to, string parameter,
            AnimatorConditionMode mode, float threshold)
        {
            var transition = from.MakeTransition(to, false);
            transition.conditions = new AnimatorCondition[] {
                new AnimatorCondition {
                    mode = mode,
                    parameter = parameter,
                    threshold = threshold,
                }
            };
        }

        /// <summary>
        /// その軸が無回転の近傍にあることを表す条件を作ります。
        /// 無回転がパラメーター範囲の端にある軸（X/Z は左端 = 0）では、
        /// 到達し得ない側の条件を作りません。
        /// </summary>
        static AnimatorCondition[] NeutralConditions(
            ConstVariables.BodyRotationAxis axis, string guid)
        {
            var parameter = $"{axis.ParameterPrefix}_{guid}";
            var neutral = axis.NeutralValue;
            var conditions = new List<AnimatorCondition>(2);

            if (neutral - RotationEpsilon > 0f)
            {
                conditions.Add(new AnimatorCondition
                {
                    mode = AnimatorConditionMode.Greater,
                    parameter = parameter,
                    threshold = neutral - RotationEpsilon,
                });
            }

            if (neutral + RotationEpsilon < 1f)
            {
                conditions.Add(new AnimatorCondition
                {
                    mode = AnimatorConditionMode.Less,
                    parameter = parameter,
                    threshold = neutral + RotationEpsilon,
                });
            }

            return conditions.ToArray();
        }

        public enum TrackingType
        {
            Base,
            Head,
            Arm,
            Foot,
            Finger,
            Face,
            Action,
            Space,
            Mirror
        }

        public AnimatorControllerLayer ActiveTrackingLayer(TrackingType type, string param, string guid,
            string activePrefix = ConstVariables.OnPlayParamPrefix)
        {
            return TrackingLayer(type, param, guid,
                (layer, offToOn, onToOff, onState, offState) =>
                {
                    AnimatorUtility.CreateActiveTransition(onState, offToOn, onToOff, param, $"{activePrefix}_{guid}");
                    AnimatorUtility.CreateLoopTransition(onState, $"{ConstVariables.DummyParamPrefix}_{guid}", true);
                });
        }

        public AnimatorControllerLayer ConstantTrackingLayer(TrackingType type, string param, string guid)
        {
            return TrackingLayer(type, param, guid, (layer, offToOn, onToOff, onState, offState) =>
            {
                AnimatorUtility.CreateLoopTransition(onState, $"{ConstVariables.DummyParamPrefix}_{guid}", true);
            });
        }

        private AnimatorControllerLayer TrackingLayer(
            TrackingType type, string param, string guid,
            Action<AnimatorControllerLayer, AnimatorStateTransition, AnimatorStateTransition, AnimatorState, AnimatorState> onSetTrasitions)
        {
            // レイヤー作成
            AnimatorControllerLayer layer = new AnimatorControllerLayer
            {
                name = param,
                defaultWeight = 0f,
                stateMachine = new AnimatorStateMachine(),
                blendingMode = AnimatorLayerBlendingMode.Override
            };

            // ステートの初期化
            var offIdleState = layer.stateMachine.AddState("OffIdle");
            offIdleState.writeDefaultValues = writeDefault_;
            offIdleState.motion = MotionBuilder.NoneAnimation;

            var offConState = layer.stateMachine.AddState("OnToOff");
            offConState.writeDefaultValues = writeDefault_;
            offConState.motion = MotionBuilder.NoneAnimation;

            // var onIdleState = layer.stateMachine.AddState("OnIdle");
            // onIdleState.writeDefaultValues = writeDefault_;
            // onIdleState.motion = noneClip;

            var onConState = layer.stateMachine.AddState("OnIdle");
            onConState.writeDefaultValues = writeDefault_;
            onConState.motion = MotionBuilder.NoneAnimation;

            // コンポーネント
            switch (type)
            {
                case TrackingType.Base:
                    var locoOn = offConState.AddSafeStateMachineBehaviour<VRCAnimatorLocomotionControl>();
                    locoOn.disableLocomotion = false;
                    var locoOff = onConState.AddSafeStateMachineBehaviour<VRCAnimatorLocomotionControl>();
                    locoOff.disableLocomotion = true;
                    break;

                case TrackingType.Head:
                    ApplyTrackingLayer(offConState, onConState,
                        off => off.trackingHead = VRC_AnimatorTrackingControl.TrackingType.Tracking,
                        on => on.trackingHead = VRC_AnimatorTrackingControl.TrackingType.Animation);
                    break;

                case TrackingType.Arm:
                    ApplyTrackingLayer(offConState, onConState,
                        off =>
                        {
                            off.trackingLeftHand = VRC_AnimatorTrackingControl.TrackingType.Tracking;
                            off.trackingRightHand = VRC_AnimatorTrackingControl.TrackingType.Tracking;
                        },
                        on =>
                        {
                            on.trackingLeftHand = VRC_AnimatorTrackingControl.TrackingType.Animation;
                            on.trackingRightHand = VRC_AnimatorTrackingControl.TrackingType.Animation;
                        });
                    break;

                case TrackingType.Foot:
                    ApplyTrackingLayer(offConState, onConState,
                        off =>
                        {
                            off.trackingLeftFoot = VRC_AnimatorTrackingControl.TrackingType.Tracking;
                            off.trackingRightFoot = VRC_AnimatorTrackingControl.TrackingType.Tracking;
                            off.trackingHip = VRC_AnimatorTrackingControl.TrackingType.Tracking;
                        },
                        on =>
                        {
                            on.trackingLeftFoot = VRC_AnimatorTrackingControl.TrackingType.Animation;
                            on.trackingRightFoot = VRC_AnimatorTrackingControl.TrackingType.Animation;
                            on.trackingHip = VRC_AnimatorTrackingControl.TrackingType.Animation;
                        });
                    break;

                case TrackingType.Finger:
                    var gestureOff = offConState.AddSafeStateMachineBehaviour<VRCPlayableLayerControl>();
                    gestureOff.layer = VRC_PlayableLayerControl.BlendableLayer.Gesture;
                    gestureOff.goalWeight = 1f;
                    var gestureOn = onConState.AddSafeStateMachineBehaviour<VRCPlayableLayerControl>();
                    gestureOn.layer = VRC_PlayableLayerControl.BlendableLayer.Gesture;
                    gestureOn.goalWeight = 0f;
                    ApplyTrackingLayer(offConState, onConState,
                        off =>
                        {
                            off.trackingLeftFingers = VRC_AnimatorTrackingControl.TrackingType.Tracking;
                            off.trackingRightFingers = VRC_AnimatorTrackingControl.TrackingType.Tracking;
                        },
                        on =>
                        {
                            on.trackingLeftFingers = VRC_AnimatorTrackingControl.TrackingType.Animation;
                            on.trackingRightFingers = VRC_AnimatorTrackingControl.TrackingType.Animation;
                        });
                    break;

                case TrackingType.Face:
                    var fxOff = offConState.AddSafeStateMachineBehaviour<VRCAnimatorLayerControl>();
                    fxOff.playable = VRC_AnimatorLayerControl.BlendableLayer.FX;
                    fxOff.layer = 1;
                    fxOff.goalWeight = 0f;
                    var fxOn = onConState.AddSafeStateMachineBehaviour<VRCAnimatorLayerControl>();
                    fxOn.playable = VRC_AnimatorLayerControl.BlendableLayer.FX;
                    fxOn.layer = 1;
                    fxOn.goalWeight = 1f;
                    break;

                case TrackingType.Action:
                    if (poseLibrary_.suppressAdditiveAnimator)
                    {
                        var additiveOff = offConState.AddSafeStateMachineBehaviour<VRCPlayableLayerControl>();
                        additiveOff.layer = VRC_PlayableLayerControl.BlendableLayer.Additive;
                        additiveOff.goalWeight = 1f;
                        var additiveOn = onConState.AddSafeStateMachineBehaviour<VRCPlayableLayerControl>();
                        additiveOn.layer = VRC_PlayableLayerControl.BlendableLayer.Additive;
                        additiveOn.goalWeight = 0f;
                    }

                    var actionOff = onConState.AddSafeStateMachineBehaviour<VRCPlayableLayerControl>();
                    actionOff.layer = VRC_PlayableLayerControl.BlendableLayer.Action;
                    actionOff.goalWeight = 0f;

                    break;

                case TrackingType.Space:
                    var spaceEnter = onConState.AddSafeStateMachineBehaviour<VRCAnimatorTemporaryPoseSpace>();
                    spaceEnter.enterPoseSpace = true;
                    var spaceExit = offConState.AddSafeStateMachineBehaviour<VRCAnimatorTemporaryPoseSpace>();
                    spaceExit.enterPoseSpace = false;

                    break;

                case TrackingType.Mirror:
                    var mirrorOffDriver = offConState.AddSafeParameterDriver();
                    mirrorOffDriver.parameters.Add(new VRC_AvatarParameterDriver.Parameter
                    {
                        type = VRC_AvatarParameterDriver.ChangeType.Set,
                        name = $"{ConstVariables.MirrorCycleOffsetParamPrefix}_{guid}",
                        value = 0f,
                    });

                    var mirrorOnDriver = onConState.AddSafeParameterDriver();
                    mirrorOnDriver.parameters.Add(new VRC_AvatarParameterDriver.Parameter
                    {
                        type = VRC_AvatarParameterDriver.ChangeType.Set,
                        name = $"{ConstVariables.MirrorCycleOffsetParamPrefix}_{guid}",
                        value = 0.5f,
                    });
                    break;
            }

            // 遷移の設定
            var fromOffToOn = offIdleState.MakeTransition(onConState, false);
            fromOffToOn.conditions = new AnimatorCondition[] {
                new AnimatorCondition {
                mode = AnimatorConditionMode.If,
                parameter = param,
                }
            };

            var fromOnToOff = onConState.MakeTransition(offConState, false);
            fromOnToOff.conditions = new AnimatorCondition[] {
                new AnimatorCondition {
                mode = AnimatorConditionMode.IfNot,
                parameter = param,
                }
            };

            var fromOffToOff = offConState.MakeTransition(offIdleState, false);
            fromOffToOff.conditions = new AnimatorCondition[] {
                new AnimatorCondition {
                mode = AnimatorConditionMode.IfNot,
                parameter = $"{ConstVariables.DummyParamPrefix}_{guid}",
                }
            };

            // Avatar Freeze 中はプレイヤーが自由にマップを歩けるようにするため、
            // Base（移動ロック）と立ち状態での APL 側 Space（視点追従）を一時解除し、
            // 解除時に自動で復帰させます。
            // ループ遷移（Dummy == false）より必ず前に積んで優先させる必要があります。
            var applyFreezeBypass = poseLibrary_ != null && poseLibrary_.UseAvatarFreeze &&
                (type == TrackingType.Base || type == TrackingType.Space);
            if (applyFreezeBypass)
            {
                var freezeParam = $"{ConstVariables.AvatarFreezeParamPrefix}_{guid}";
                var freezeExit = onConState.MakeTransition(offConState, false);
                if (type == TrackingType.Space)
                {
                    // Crouch / Prone 中（Upright <= 0.7）は TemporaryPoseSpace を維持して
                    // 視点の沈み込みを防ぎ、立ち上がった時点（Upright > 0.7）で通常視点へ戻します。
                    freezeExit.conditions = new[]
                    {
                        new AnimatorCondition
                        {
                            mode = AnimatorConditionMode.If,
                            parameter = freezeParam,
                        },
                        new AnimatorCondition
                        {
                            mode = AnimatorConditionMode.Greater,
                            parameter = "Upright",
                            threshold = 0.7f,
                        }
                    };
                }
                else
                {
                    freezeExit.conditions = new[]
                    {
                        new AnimatorCondition
                        {
                            mode = AnimatorConditionMode.If,
                            parameter = freezeParam,
                        }
                    };
                }
            }

            // PoseSpaceの設定用（Loopより優先するためにここで挿し込む）
            onSetTrasitions?.Invoke(layer, fromOffToOn, fromOnToOff, onConState, offIdleState);

            // CreateActiveTransition が fromOffToOn.conditions を上書きするため、
            // Freeze 中の再突入防止条件は onSetTrasitions の後に追加します。
            if (applyFreezeBypass)
            {
                var freezeParam = $"{ConstVariables.AvatarFreezeParamPrefix}_{guid}";
                var enterConds = fromOffToOn.conditions.ToList();
                enterConds.Add(new AnimatorCondition
                {
                    mode = AnimatorConditionMode.IfNot,
                    parameter = freezeParam,
                });
                fromOffToOn.conditions = enterConds.ToArray();
            }

            return layer;
        }

        /// <summary>
        /// Avatar Freeze（Decoy Clone）有効時に全身トラッキングを Animation へロックし
        /// （ストレッチ防止）、移動（Locomotion）を強制有効化するレイヤーを生成します。
        /// GoGoLoco 等の Crouch / Prone 用 TemporaryPoseSpace を壊さないよう、
        /// このレイヤーでは VRCAnimatorTemporaryPoseSpace を一切変更しません。
        /// 解除時は姿勢（立ち / しゃがみ・伏せ）に応じてトラッキングと Gesture を復元します。
        /// </summary>
        public AnimatorControllerLayer AvatarFreezeTrackingLayer(string layerName, AvatarPoseData poseLibrary)
        {
            var freezeParam = $"{ConstVariables.AvatarFreezeParamPrefix}_{poseLibrary.Guid}";
            var dummyParam = $"{ConstVariables.DummyParamPrefix}_{poseLibrary.Guid}";

            var layer = new AnimatorControllerLayer
            {
                name = layerName,
                defaultWeight = 0f,
                stateMachine = new AnimatorStateMachine(),
                blendingMode = AnimatorLayerBlendingMode.Override,
            };

            var unfrozenState = layer.stateMachine.AddState("Unfrozen");
            unfrozenState.writeDefaultValues = writeDefault_;
            unfrozenState.motion = MotionBuilder.NoneAnimation;
            layer.stateMachine.defaultState = unfrozenState;

            // 最初の 0.05s（2〜3 フレーム）はライブ IK（頭の傾き・手の位置・脚・しゃがみ・伏せ）を
            // 維持したまま VRCConstraintManager の FreezeToWorld キャプチャを確実に完了させ、
            // その直後にトラッキングを Animation ロックしてストレッチ・干渉を完全に防ぎます。
            var preFreezeState = layer.stateMachine.AddState("PreFreeze");
            preFreezeState.writeDefaultValues = writeDefault_;
            preFreezeState.motion = MotionBuilder.CreateFrameAnimation(0.05f);

            var frozenState = layer.stateMachine.AddState("Frozen");
            frozenState.writeDefaultValues = writeDefault_;
            frozenState.motion = MotionBuilder.NoneAnimation;

            // 全身の IK / 指トラッキングを Animation に固定して伸び・追従を完全に防ぐ
            var lockTracking = frozenState.AddSafeStateMachineBehaviour<VRCAnimatorTrackingControl>();
            lockTracking.trackingHead = VRC_AnimatorTrackingControl.TrackingType.Animation;
            lockTracking.trackingLeftHand = VRC_AnimatorTrackingControl.TrackingType.Animation;
            lockTracking.trackingRightHand = VRC_AnimatorTrackingControl.TrackingType.Animation;
            lockTracking.trackingHip = VRC_AnimatorTrackingControl.TrackingType.Animation;
            lockTracking.trackingLeftFoot = VRC_AnimatorTrackingControl.TrackingType.Animation;
            lockTracking.trackingRightFoot = VRC_AnimatorTrackingControl.TrackingType.Animation;
            lockTracking.trackingLeftFingers = VRC_AnimatorTrackingControl.TrackingType.Animation;
            lockTracking.trackingRightFingers = VRC_AnimatorTrackingControl.TrackingType.Animation;

            // 透明状態のプレイヤー自身がマップ内を自由に移動できるよう Locomotion を有効化
            var allowMove = frozenState.AddSafeStateMachineBehaviour<VRCAnimatorLocomotionControl>();
            allowMove.disableLocomotion = false;

            // 移動中のハンドジェスチャーが固定中のデコイの手指を動かさないよう抑制
            var gestureOff = frozenState.AddSafeStateMachineBehaviour<VRCPlayableLayerControl>();
            gestureOff.layer = VRC_PlayableLayerControl.BlendableLayer.Gesture;
            gestureOff.goalWeight = 0f;

            // 解除時の復元ステート（通常立ち・4pt+/FBT 用: 全8部位を Tracking に復元。
            // ポーズ再生中の部位は既存 ConstantTrackingLayer のループが次フレームで再ロックする）
            var restoreState = layer.stateMachine.AddState("Restore");
            restoreState.writeDefaultValues = writeDefault_;
            restoreState.motion = MotionBuilder.FrameAnimation;

            var restoreTracking = restoreState.AddSafeStateMachineBehaviour<VRCAnimatorTrackingControl>();
            restoreTracking.trackingHead = VRC_AnimatorTrackingControl.TrackingType.Tracking;
            restoreTracking.trackingLeftHand = VRC_AnimatorTrackingControl.TrackingType.Tracking;
            restoreTracking.trackingRightHand = VRC_AnimatorTrackingControl.TrackingType.Tracking;
            restoreTracking.trackingHip = VRC_AnimatorTrackingControl.TrackingType.Tracking;
            restoreTracking.trackingLeftFoot = VRC_AnimatorTrackingControl.TrackingType.Tracking;
            restoreTracking.trackingRightFoot = VRC_AnimatorTrackingControl.TrackingType.Tracking;
            restoreTracking.trackingLeftFingers = VRC_AnimatorTrackingControl.TrackingType.Tracking;
            restoreTracking.trackingRightFingers = VRC_AnimatorTrackingControl.TrackingType.Tracking;

            var gestureOn = restoreState.AddSafeStateMachineBehaviour<VRCPlayableLayerControl>();
            gestureOn.layer = VRC_PlayableLayerControl.BlendableLayer.Gesture;
            gestureOn.goalWeight = 1f;

            // Desktop / 3pt VR の Crouch・Prone 中に解除したとき用:
            // GoGoLoco 等の座り・伏せ脚を IK で崩さないよう LeftFoot / RightFoot は Animation のまま保持し、
            // 立ち上がり（Upright > 0.7）または 4pt+/FBT 切り替え時に Restore 経由で足も Tracking へ戻す。
            var restoreLowPostureState = layer.stateMachine.AddState("RestoreLowPosture");
            restoreLowPostureState.writeDefaultValues = writeDefault_;
            restoreLowPostureState.motion = MotionBuilder.NoneAnimation;

            var restoreLowTracking = restoreLowPostureState.AddSafeStateMachineBehaviour<VRCAnimatorTrackingControl>();
            restoreLowTracking.trackingHead = VRC_AnimatorTrackingControl.TrackingType.Tracking;
            restoreLowTracking.trackingLeftHand = VRC_AnimatorTrackingControl.TrackingType.Tracking;
            restoreLowTracking.trackingRightHand = VRC_AnimatorTrackingControl.TrackingType.Tracking;
            restoreLowTracking.trackingHip = VRC_AnimatorTrackingControl.TrackingType.Tracking;
            restoreLowTracking.trackingLeftFoot = VRC_AnimatorTrackingControl.TrackingType.Animation;
            restoreLowTracking.trackingRightFoot = VRC_AnimatorTrackingControl.TrackingType.Animation;
            restoreLowTracking.trackingLeftFingers = VRC_AnimatorTrackingControl.TrackingType.Tracking;
            restoreLowTracking.trackingRightFingers = VRC_AnimatorTrackingControl.TrackingType.Tracking;

            var gestureOnLow = restoreLowPostureState.AddSafeStateMachineBehaviour<VRCPlayableLayerControl>();
            gestureOnLow.layer = VRC_PlayableLayerControl.BlendableLayer.Gesture;
            gestureOnLow.goalWeight = 1f;

            var enterPre = unfrozenState.MakeTransition(preFreezeState, false);
            enterPre.conditions = new[]
            {
                new AnimatorCondition
                {
                    mode = AnimatorConditionMode.If,
                    parameter = freezeParam,
                }
            };

            var preToFrozen = preFreezeState.MakeTransition(frozenState, true);
            preToFrozen.exitTime = 1f;

            var preCancel = preFreezeState.MakeTransition(unfrozenState, false);
            preCancel.conditions = new[]
            {
                new AnimatorCondition
                {
                    mode = AnimatorConditionMode.IfNot,
                    parameter = freezeParam,
                }
            };

            // 解除遷移はループ遷移より先に積んで最優先にする
            var exitLowPosture = frozenState.MakeTransition(restoreLowPostureState, false);
            exitLowPosture.conditions = new[]
            {
                new AnimatorCondition
                {
                    mode = AnimatorConditionMode.IfNot,
                    parameter = freezeParam,
                },
                new AnimatorCondition
                {
                    mode = AnimatorConditionMode.Less,
                    parameter = "Upright",
                    threshold = 0.7f,
                },
                new AnimatorCondition
                {
                    mode = AnimatorConditionMode.Less,
                    parameter = "TrackingType",
                    threshold = 4,
                },
            };

            var exit = frozenState.MakeTransition(restoreState, false);
            exit.conditions = new[]
            {
                new AnimatorCondition
                {
                    mode = AnimatorConditionMode.IfNot,
                    parameter = freezeParam,
                }
            };

            // 固定中に Base 側（GoGoLoco 等）が Stand/Crouch/Prone を切り替えてトラッキングを上書きしても
            // 即座に Animation ロックを維持し続けるためのループ遷移
            AnimatorUtility.CreateLoopTransition(frozenState, dummyParam, true);

            var lowReFreeze = restoreLowPostureState.MakeTransition(preFreezeState, false);
            lowReFreeze.conditions = new[]
            {
                new AnimatorCondition
                {
                    mode = AnimatorConditionMode.If,
                    parameter = freezeParam,
                }
            };

            var lowStandUp = restoreLowPostureState.MakeTransition(restoreState, false);
            lowStandUp.conditions = new[]
            {
                new AnimatorCondition
                {
                    mode = AnimatorConditionMode.Greater,
                    parameter = "Upright",
                    threshold = 0.7f,
                }
            };

            var lowToFbt = restoreLowPostureState.MakeTransition(restoreState, false);
            lowToFbt.conditions = new[]
            {
                new AnimatorCondition
                {
                    mode = AnimatorConditionMode.Greater,
                    parameter = "TrackingType",
                    threshold = 3,
                }
            };

            var restoreDone = restoreState.MakeTransition(unfrozenState, true);
            restoreDone.exitTime = 1f;

            return layer;
        }

        private static void ApplyTrackingLayer(
            AnimatorState offState, AnimatorState onState,
            Action<VRCAnimatorTrackingControl> configureOff,
            Action<VRCAnimatorTrackingControl> configureOn)
        {
            var offCon = offState.AddSafeStateMachineBehaviour<VRCAnimatorTrackingControl>();
            var onCon = onState.AddSafeStateMachineBehaviour<VRCAnimatorTrackingControl>();
            configureOff(offCon);
            configureOn(onCon);
        }

        // Pose transition helpers
        public const float VariationIdleThreshold = 1f / 512f;

        private float PoseTransitionDuration =>
            poseLibrary_ != null ? Mathf.Max(0f, poseLibrary_.poseTransitionDuration) : 0f;

        public static AnimatorCondition[] BuildIdleExitConditions(AvatarPoseData poseLibrary)
        {
            var guid = poseLibrary.Guid;
            var conditions = new AnimatorCondition[ConstVariables.PoseFlagCount];
            for (int i = 0; i < ConstVariables.PoseFlagCount; i++)
            {
                conditions[i] = new AnimatorCondition
                {
                    mode = AnimatorConditionMode.Equals,
                    parameter = $"{ConstVariables.FlagParamPrefix}_{guid}_{i}",
                    threshold = 0,
                };
            }
            return conditions;
        }

        private static AnimatorCondition[] IdleExitConditions(string guid)
        {
            var conditions = new AnimatorCondition[ConstVariables.PoseFlagCount];
            for (int i = 0; i < ConstVariables.PoseFlagCount; i++)
            {
                conditions[i] = new AnimatorCondition
                {
                    mode = AnimatorConditionMode.Equals,
                    parameter = $"{ConstVariables.FlagParamPrefix}_{guid}_{i}",
                    threshold = 0,
                };
            }
            return conditions;
        }

        public static void ConfigurePoseTransition(
            AnimatorStateTransition transition,
            float duration,
            TransitionInterruptionSource interruption = TransitionInterruptionSource.None)
        {
            transition.hasFixedDuration = true;
            transition.duration = duration;
            if (duration > 0f && interruption != TransitionInterruptionSource.None)
            {
                transition.interruptionSource = interruption;
                transition.orderedInterruption = true;
            }
        }

        // Per-category variation slider helpers
        private static (float lowBound, float highBound, bool hasUpperBound) GetVariationBounds(PoseEntry pose)
        {
            int total = Mathf.Max(1, pose.VariationCount);
            float usableRange = 1f - VariationIdleThreshold;
            float segment = usableRange / total;
            float hyst = Mathf.Min(VariationIdleThreshold, segment * 0.25f);
            int idx = Mathf.Clamp(pose.VariationIndex, 0, total - 1);
            float low = VariationIdleThreshold + idx * segment;
            float high = VariationIdleThreshold + (idx + 1) * segment;
            float lowBound = idx == 0 ? VariationIdleThreshold : low - hyst;
            bool hasUpperBound = idx < total - 1;
            float highBound = hasUpperBound ? high + hyst : 1.01f;
            return (lowBound, highBound, hasUpperBound);
        }

        private static AnimatorCondition[] VariationEntryConditions(PoseEntry pose)
        {
            var (lowBound, highBound, hasUpperBound) = GetVariationBounds(pose);
            string vp = pose.VariationParameter;
            if (!hasUpperBound)
            {
                return new[]
                {
                    new AnimatorCondition { mode = AnimatorConditionMode.Greater, parameter = vp, threshold = lowBound }
                };
            }
            return new[]
            {
                new AnimatorCondition { mode = AnimatorConditionMode.Greater, parameter = vp, threshold = lowBound },
                new AnimatorCondition { mode = AnimatorConditionMode.Less, parameter = vp, threshold = highBound }
            };
        }

        private static void AddVariationExitTransitions(
            AnimatorState poseState,
            AnimatorState target,
            PoseEntry pose,
            float transitionDuration = 0f,
            TransitionInterruptionSource interruption = TransitionInterruptionSource.None)
        {
            var (lowBound, highBound, hasUpperBound) = GetVariationBounds(pose);
            string vp = pose.VariationParameter;
            var t1 = poseState.MakeTransition(target, false);
            t1.conditions = new[] { new AnimatorCondition { mode = AnimatorConditionMode.Less, parameter = vp, threshold = lowBound } };
            ConfigurePoseTransition(t1, transitionDuration, interruption);
            if (hasUpperBound)
            {
                var t2 = poseState.MakeTransition(target, false);
                t2.conditions = new[] { new AnimatorCondition { mode = AnimatorConditionMode.Greater, parameter = vp, threshold = highBound } };
                ConfigurePoseTransition(t2, transitionDuration, interruption);
            }
        }

        public void AddParamLayer(
            AnimatorControllerLayer layer, PoseEntry pose,
            List<string> intParameters, List<string> variationParameters, string guid,
            AnimatorState defaultState, AnimatorState resetState, AnimatorState preResetState)
        {
            /*
             * 基本的な処理の流れは
             * Default => Reserve => Pose => (PreReset =>) Reset => Default
             * のループ。
             * 
             * Reserveでパラメーターの同期、Resetでパラメーターの初期化を行う
             * Loopアニメーションの場合は、再生終了後にPreResetを経由する
             */
            bool isMove = MotionBuilder.IsMoveAnimation(pose.animationClip);
            var anim = MotionBuilder.SafeAnimation(pose.animationClip, pose.beforeAnimationClip, pose.afterAnimationClip);

            // 準備ステートの作成
            var reserveState = layer.stateMachine.AddState("Reserve_" + pose.Value.ToString());
            reserveState.motion = MotionBuilder.FrameAnimation;
            reserveState.writeDefaultValues = writeDefault_;
            {
                var trackingOnParam = reserveState.AddSafeParameterDriver();
                trackingOnParam.parameters.Add(new VRC_AvatarParameterDriver.Parameter
                {
                    type = VRC_AvatarParameterDriver.ChangeType.Set,
                    name = $"{ConstVariables.SpeedParamPrefix}_{guid}",
                    value = pose.tracking.motionSpeed == 0f ? 0f : 0.5f,
                });
                trackingOnParam.parameters.Add(new VRC_AvatarParameterDriver.Parameter
                {
                    type = VRC_AvatarParameterDriver.ChangeType.Set,
                    name = $"{ConstVariables.ActionParamPrefix}_{guid}",
                    value = 1f,
                });
                trackingOnParam.parameters.AddRange(
                    pose.GetAnimatorFlag().Select((flag, index) => new VRC_AvatarParameterDriver.Parameter
                    {
                        type = VRC_AvatarParameterDriver.ChangeType.Set,
                        name = $"{ConstVariables.FlagParamPrefix}_{guid}_{index}",
                        value = flag
                    })
                );
                trackingOnParam.parameters.Add(new VRC_AvatarParameterDriver.Parameter
                {
                    type = VRC_AvatarParameterDriver.ChangeType.Set,
                    name = $"{ConstVariables.OnPlayParamPrefix}_{guid}",
                    value = 1f,
                });
                if (poseLibrary_.suppressAdditiveAnimator)
                {
                    var action = reserveState.AddSafeStateMachineBehaviour<VRCPlayableLayerControl>();
                    action.layer = VRC_PlayableLayerControl.BlendableLayer.Action;
                    action.goalWeight = 1f;
                }
            }

            // メインステートの作成
            var poseState = layer.stateMachine.AddState("Pose_" + pose.Value.ToString());
            poseState.writeDefaultValues = writeDefault_;
            poseState.motion = MotionBuilder.PartAnimation(anim, MotionBuilder.AnimationPart.None);
            if (isMove)
            {
                // スピードを制御可能にする
                poseState.speed = pose.tracking.motionSpeed * 2f;
                poseState.speedParameterActive = true;
                poseState.speedParameter = $"{ConstVariables.SpeedParamPrefix}_{guid}";
            }
            if (pose.audioClip)
            {
                var vapa = poseState.AddSafeStateMachineBehaviour<VRCAnimatorPlayAudio>();
                vapa.SourcePath = $"{ConstVariables.AudioParamPrefix}_{guid}";
                vapa.VolumeApplySettings = VRC_AnimatorPlayAudio.ApplySettings.NeverApply;
                vapa.PitchApplySettings = VRC_AnimatorPlayAudio.ApplySettings.NeverApply;
                vapa.ClipsApplySettings = VRC_AnimatorPlayAudio.ApplySettings.AlwaysApply;
                vapa.Clips = new AudioClip[] { pose.audioClip };
                vapa.LoopApplySettings = VRC_AnimatorPlayAudio.ApplySettings.AlwaysApply;
                vapa.Loop = pose.tracking.loop;
                vapa.PlayOnEnter = true;
                vapa.StopOnEnter = false;
                vapa.PlayOnExit = false;
                vapa.StopOnExit = true;
            }

            // 遷移を作成
            AnimatorState entryTarget = reserveState;
            if (pose.beforeAnimationClip)
            {
                // beforeAnimationClip を持つポーズへ切り替えるときだけ 1 フレーム Flag=0 を出して
                // Motion/FX レイヤーを Default 経由の Before ステートへ導きます。
                var beforeResetState = layer.stateMachine.AddState("BeforeReset_" + pose.Value.ToString());
                beforeResetState.motion = MotionBuilder.FrameAnimation;
                beforeResetState.writeDefaultValues = writeDefault_;
                var clearFlags = beforeResetState.AddSafeParameterDriver();
                for (int i = 0; i < ConstVariables.PoseFlagCount; i++)
                {
                    clearFlags.parameters.Add(new VRC_AvatarParameterDriver.Parameter
                    {
                        type = VRC_AvatarParameterDriver.ChangeType.Set,
                        name = $"{ConstVariables.FlagParamPrefix}_{guid}_{i}",
                        value = 0,
                    });
                }
                beforeResetState.MakeTransition(reserveState, true);
                entryTarget = beforeResetState;
            }

            var joinTransition = defaultState.MakeTransition(entryTarget, false);
            if (pose.UseVariationSlider)
            {
                joinTransition.conditions = VariationEntryConditions(pose);
            }
            else
            {
                joinTransition.conditions = new AnimatorCondition[] {
                    new AnimatorCondition () {
                    mode = AnimatorConditionMode.Equals,
                    parameter = pose.Parameter,
                    threshold = pose.Value
                    }
                };
            }

            // 侵入経路
            if (pose.beforeAnimationClip)
            {
                // メインステートの作成
                var beforeState = layer.stateMachine.AddState("Before_" + pose.Value.ToString());
                beforeState.writeDefaultValues = writeDefault_;
                beforeState.mirrorParameterActive = true;
                beforeState.mirrorParameter = $"{ConstVariables.MirrorParamPrefix}_{guid}";
                beforeState.motion = MotionBuilder.PartAnimation(pose.beforeAnimationClip, MotionBuilder.AnimationPart.None);

                // バイパスの作成
                var bypassTransition = reserveState.MakeTransition(beforeState, true);
                bypassTransition.duration = 0.1f;

                // メインへの移行
                beforeState.MakeTransition(poseState, true);
            }
            else
            {
                // メインへの移行
                reserveState.MakeTransition(poseState, true);
            }

            // 脱出経路: 別ポーズへ切り替えるときに Flag/OnPlay が一瞬 0 に落ちないよう
            // Reset ではなく Default へ戻します（全パラメーターが 0 のときだけ Default -> Reset が発火）。
            if (pose.UseVariationSlider)
            {
                AddVariationExitTransitions(poseState, defaultState, pose);
            }
            else
            {
                var leftTransition = poseState.MakeTransition(defaultState, false);
                leftTransition.conditions = new[]
                {
                    new AnimatorCondition
                    {
                        mode = AnimatorConditionMode.NotEqual,
                        parameter = pose.Parameter,
                        threshold = pose.Value
                    }
                };
            }

            // 他パラメーター（別カテゴリのリクエスト：通常トグル Int や他カテゴリの Variation Slider）が
            // 操作されたら自身のパラメーターを PreReset で 0 に戻してから Default 経由で新ポーズへ切り替えます。
            foreach (var otherInt in intParameters)
            {
                if (otherInt == pose.Parameter) continue;
                var preResetTransition = poseState.MakeTransition(preResetState, false);
                preResetTransition.conditions = new[]
                {
                    new AnimatorCondition
                    {
                        mode = AnimatorConditionMode.NotEqual,
                        parameter = otherInt,
                        threshold = 0
                    }
                };
            }
            foreach (var otherVar in variationParameters)
            {
                if (otherVar == pose.VariationParameter) continue;
                var preResetTransition = poseState.MakeTransition(preResetState, false);
                preResetTransition.conditions = new[]
                {
                    new AnimatorCondition
                    {
                        mode = AnimatorConditionMode.Greater,
                        parameter = otherVar,
                        threshold = VariationIdleThreshold
                    }
                };
            }

            if (!pose.tracking.loop)
            {
                poseState.MakeTransition(preResetState, true);
            }
        }
        public AnimatorControllerLayer AudioVolumeLayer(string param, string obj, float volume)
        {
            // レイヤー作成
            AnimatorControllerLayer layer = new AnimatorControllerLayer
            {
                name = param,
                defaultWeight = 0f,
                stateMachine = new AnimatorStateMachine(),
                blendingMode = AnimatorLayerBlendingMode.Override
            };

            // ステートの初期化
            var defaultState = layer.stateMachine.AddState("Default");
            defaultState.writeDefaultValues = writeDefault_;
            defaultState.motion = MotionBuilder.FrameAnimation;
            var noneClip = MotionBuilder.CreateFrameAnimation(DynamicVariables.Settings.paramRate);

            var count = 100;
            var step = 1f / (float)count;
            var shift = 1f / 512f;
            for (int i = -1; i < count + 1; i++)
            {
                float v = (float)(i) / (float)count;
                // メインステートの作成
                var poseState = layer.stateMachine.AddState("Volume_" + i.ToString());
                poseState.writeDefaultValues = writeDefault_;
                poseState.motion = noneClip;

                var vapa = poseState.AddSafeStateMachineBehaviour<VRCAnimatorPlayAudio>();
                vapa.SourcePath = obj;
                vapa.VolumeApplySettings = VRC_AnimatorPlayAudio.ApplySettings.AlwaysApply;
                vapa.Volume = new Vector2(v * volume, v * volume);
                vapa.PitchApplySettings = VRC_AnimatorPlayAudio.ApplySettings.NeverApply;
                vapa.ClipsApplySettings = VRC_AnimatorPlayAudio.ApplySettings.NeverApply;
                vapa.LoopApplySettings = VRC_AnimatorPlayAudio.ApplySettings.NeverApply;
                vapa.PlayOnEnter = true;
                vapa.StopOnEnter = false;
                vapa.PlayOnExit = false;
                vapa.StopOnExit = false;

                var joinTransition = defaultState.MakeTransition(poseState, false);
                joinTransition.conditions = new AnimatorCondition[]
                {
                    new AnimatorCondition()
                    {
                        mode = AnimatorConditionMode.Greater,
                        parameter = param,
                        threshold = v - shift,
                    },
                    new AnimatorCondition()
                    {
                        mode = AnimatorConditionMode.Less,
                        parameter = param,
                        threshold = v + step + shift,
                    }
                };

                // var leftTransition = poseState.AddTransition(defaultState);
                // leftTransition.canTransitionToSelf = false;
                // leftTransition.hasExitTime = true;
                // leftTransition.hasFixedDuration = true;
                // leftTransition.duration = 0.0f;

                var leftTransition_1 = poseState.MakeTransition(defaultState, false);
                leftTransition_1.conditions = new AnimatorCondition[]
                {
                    new AnimatorCondition()
                    {
                        mode = AnimatorConditionMode.Less,
                        parameter = param,
                        threshold = v - shift,
                    }
                };

                var leftTransition_2 = poseState.MakeTransition(defaultState, false);
                leftTransition_2.conditions = new AnimatorCondition[]
                {
                    new AnimatorCondition()
                    {
                        mode = AnimatorConditionMode.Greater,
                        parameter = param,
                        threshold = v + step + shift,
                    }
                };
            }

            return layer;
        }

        private static void SetTrackingFlag(VRCAvatarParameterDriver driver, string prefix, string guid, bool value)
        {
            driver.parameters.Add(new VRC_AvatarParameterDriver.Parameter
            {
                type = VRC_AvatarParameterDriver.ChangeType.Set,
                name = $"{prefix}_{guid}",
                value = value ? 1f : 0f,
            });
        }

        private static void SetTrackingDefaults(TrackingSetting tracking, string guid,
            VRCAvatarParameterDriver driver, VRCAvatarParameterDriver syncedDriver)
        {
            SetTrackingFlag(driver, ConstVariables.HeadParamPrefix, guid, tracking.head);
            SetTrackingFlag(driver, ConstVariables.ArmParamPrefix, guid, tracking.arm);
            SetTrackingFlag(driver, ConstVariables.FootParamPrefix, guid, tracking.foot);
            SetTrackingFlag(driver, ConstVariables.BaseParamPrefix, guid, tracking.locomotion);
            SetTrackingFlag(syncedDriver, ConstVariables.FingerParamPrefix, guid, tracking.finger);
            SetTrackingFlag(syncedDriver, ConstVariables.FaceParamPrefix, guid, tracking.fx);
        }

        private static AnimatorCondition[] PoseFlagConditions(int[] flags, string guid) =>
            flags.Select((flag, i) => new AnimatorCondition
            {
                mode = AnimatorConditionMode.Equals,
                parameter = $"{ConstVariables.FlagParamPrefix}_{guid}_{i}",
                threshold = flag,
            }).ToArray();

        // Only the explicit menu Reset clears Ready, even if all toggles are off.
        public AnimatorControllerLayer TrackingDefaultsLayer()
        {
            string guid = poseLibrary_.Guid;
            string ready = $"{ConstVariables.TrackingReadyParamPrefix}_{guid}";
            var machine = new AnimatorStateMachine();
            var idle = machine.AddState("Idle");
            idle.motion = MotionBuilder.FrameAnimation;
            idle.writeDefaultValues = writeDefault_;

            var idleTransition = machine.AddAnyStateTransition(idle);
            idleTransition.canTransitionToSelf = false;
            idleTransition.hasExitTime = false;
            idleTransition.conditions = IdleExitConditions(guid);
            ConfigurePoseTransition(idleTransition, 0f);

            // Share one state per preset. Remote avatars use pose defaults for
            // unsynced channels and receive Deep Sync values from the owner.
            var presets = poseLibrary_.categories.SelectMany(c => c.poses).GroupBy(p =>
            {
                var t = p.tracking;
                return (t.head, t.arm, t.foot, t.locomotion, t.finger, t.fx);
            });
            foreach (var preset in presets)
            {
                var state = machine.AddState($"Defaults_{preset.First().Index}");
                state.writeDefaultValues = writeDefault_;
                state.motion = MotionBuilder.FrameAnimation;
                var driver = state.AddSafeParameterDriver();
                var owner = state.AddSafeParameterDriver();
                owner.localOnly = true;
                SetTrackingDefaults(preset.First().tracking, guid, driver, poseLibrary_.enableDeepSync ? owner : driver);
                SetTrackingFlag(owner, ConstVariables.TrackingReadyParamPrefix, guid, true);

                foreach (var pose in preset)
                {
                    var enter = machine.AddAnyStateTransition(state);
                    enter.canTransitionToSelf = false;
                    enter.hasExitTime = false;
                    enter.AddCondition(AnimatorConditionMode.IfNot, 0f, ready);
                    enter.AddCondition(AnimatorConditionMode.IfNot, 0f, $"{ConstVariables.ResetParamPrefix}_{guid}");
                    foreach (var flag in PoseFlagConditions(pose.GetAnimatorFlag(), guid))
                        enter.AddCondition(flag.mode, flag.threshold, flag.parameter);
                    ConfigurePoseTransition(enter, 0f);
                }
            }
            return new AnimatorControllerLayer { name = ready, stateMachine = machine, defaultWeight = 0f };
        }

        public void AddFxLayer(
            PoseEntry pose,
            AnimatorControllerLayer layer,
            AnimatorState defaultState, AnimatorState resetState,
            string guid)
        {
            /*
             * 基本的な処理の流れは
             * Default => Reserve => Pose => Reset => Default
             * のループ。
             * 
             * ReserveでActionの有効化、ResetでActionの無効化を行う
             */
            bool isMove = MotionBuilder.IsMoveAnimation(pose.animationClip);
            var flags = pose.GetAnimatorFlag();
            var anim = MotionBuilder.SafeAnimation(pose.animationClip, pose.beforeAnimationClip, pose.afterAnimationClip);

            // メインステートの作成
            var poseState = layer.stateMachine.AddState("Pose_" + pose.Value.ToString());
            poseState.writeDefaultValues = writeDefault_;
            poseState.mirrorParameterActive = true;
            poseState.mirrorParameter = $"{ConstVariables.MirrorParamPrefix}_{guid}";
            poseState.motion = anim.MakeFxAnim(pose.tracking.loop);
            var trackingOnParam = poseState.AddSafeParameterDriver();
            if (poseLibrary_.enableTrackingParam)
            {
                SetTrackingFlag(trackingOnParam, ConstVariables.TrackingActiveParamPrefix, guid, true);
            }
            else
            {
                SetTrackingDefaults(pose.tracking, guid, trackingOnParam, trackingOnParam);
            }
            if (isMove)
            {
                // スピードを制御可能にする
                poseState.speed = pose.tracking.motionSpeed * 2f;
                poseState.speedParameterActive = true;
                poseState.speedParameter = $"{ConstVariables.SpeedParamPrefix}_{guid}";
                ApplyLoopingMotionCycleOffsetWorkaround(
                    poseState, pose.tracking.loop, guid);
            }

            AnimatorCondition[] inTransition = PoseFlagConditions(flags, guid);

            // 侵入経路
            var transitionDuration = PoseTransitionDuration;
            if (pose.beforeAnimationClip)
            {
                // メインステートの作成
                var beforeState = layer.stateMachine.AddState("Before_" + pose.Value.ToString());
                beforeState.writeDefaultValues = writeDefault_;
                beforeState.mirrorParameterActive = true;
                beforeState.mirrorParameter = $"{ConstVariables.MirrorParamPrefix}_{guid}";
                beforeState.motion = pose.beforeAnimationClip.MakeFxAnim(pose.tracking.loop);

                // 遷移を作成
                var joinTransition = defaultState.MakeTransition(beforeState, false);
                joinTransition.conditions = inTransition;
                ConfigurePoseTransition(joinTransition, transitionDuration);

                // バイパスの作成
                var bypassTransition = beforeState.MakeTransition(poseState, true);
                bypassTransition.duration = 0.1f;

                // レイヤーの設定
                var actionOn = beforeState.AddSafeStateMachineBehaviour<VRCPlayableLayerControl>();
                actionOn.layer = VRC_PlayableLayerControl.BlendableLayer.Action;
                actionOn.goalWeight = 1f;
                actionOn.blendDuration = transitionDuration;
            }
            else
            {
                // ポーズ同士を Reset 経由せず直接クロスフェードさせるため AnyState から遷移します。
                var joinTransition = layer.stateMachine.AddAnyStateTransition(poseState);
                joinTransition.canTransitionToSelf = false;
                joinTransition.hasExitTime = false;
                joinTransition.exitTime = 0f;
                joinTransition.conditions = inTransition;
                ConfigurePoseTransition(joinTransition, transitionDuration);

                // レイヤーの設定
                var actionOn = poseState.AddSafeStateMachineBehaviour<VRCPlayableLayerControl>();
                actionOn.layer = VRC_PlayableLayerControl.BlendableLayer.Action;
                actionOn.goalWeight = 1f;
                actionOn.blendDuration = transitionDuration;
            }

            // 脱出経路: ポーズが完全に解除されたとき（Flag==0 / Variation==0）のみ Reset へ戻します。
            var idleExitConditions = IdleExitConditions(guid);
            if (pose.afterAnimationClip)
            {
                // メインステートの作成
                var afterState = layer.stateMachine.AddState("After_" + pose.Value.ToString());
                afterState.writeDefaultValues = writeDefault_;
                afterState.mirrorParameterActive = true;
                afterState.mirrorParameter = $"{ConstVariables.MirrorParamPrefix}_{guid}";
                afterState.motion = pose.afterAnimationClip.MakeFxAnim(pose.tracking.loop);

                // 遷移を作成
                var leftTransition = poseState.MakeTransition(afterState, false);
                leftTransition.conditions = idleExitConditions;

                // バイパスを作成
                var bypassTransition = afterState.MakeTransition(resetState, true);
                bypassTransition.duration = 0.1f;
            }
            else
            {
                // 遷移を作成
                var leftTransition = poseState.MakeTransition(resetState, false);
                leftTransition.conditions = idleExitConditions;
                ConfigurePoseTransition(leftTransition, transitionDuration);
            }
        }

        private static void ApplyLoopingMotionCycleOffsetWorkaround(
            AnimatorState state,
            bool loop,
            string guid)
        {
            if (!loop)
            {
                return;
            }

            // TODO: Remove this workaround when supported Unity versions no longer require a
            // cycle-offset parameter to keep mirrored looping motion synchronized. Keep this
            // Unity-specific behavior isolated here instead of duplicating it across builders.
            state.cycleOffsetParameterActive = true;
            state.cycleOffsetParameter =
                $"{ConstVariables.MirrorCycleOffsetParamPrefix}_{guid}";
        }

        public void AddLocomotionLayer(
            PoseEntry pose,
            AnimatorControllerLayer layer,
            AnimatorState defaultState,
            bool height, bool speed, bool mirror,
            bool rotation,
            string guid,
            bool useAnyStateIdleExit = false)
        {
            bool isMove = MotionBuilder.IsMoveAnimation(pose.animationClip);
            var flags = pose.GetAnimatorFlag();
            var anim = MotionBuilder.SafeAnimation(
                pose.animationClip, pose.beforeAnimationClip, pose.afterAnimationClip);

            // メインステートの作成
            var poseState = layer.stateMachine.AddState("Pose_" + pose.Value.ToString());
            poseState.writeDefaultValues = writeDefault_;
            poseState.mirrorParameterActive = true;
            poseState.mirrorParameter = $"{ConstVariables.MirrorParamPrefix}_{guid}";
            poseState.motion = anim.MakeLocomotionAnim(
                pose.tracking.loop, height, speed, guid, rotation, Vector3.zero);
            if (isMove)
            {
                // スピードを制御可能にする
                poseState.speed = pose.tracking.motionSpeed * 2f;
                poseState.speedParameterActive = true;
                poseState.speedParameter = $"{ConstVariables.SpeedParamPrefix}_{guid}";
                ApplyLoopingMotionCycleOffsetWorkaround(
                    poseState, pose.tracking.loop, guid);
            }

            AnimatorCondition[] entryConditions = flags.Select((flag, i) => new AnimatorCondition
            {
                mode = AnimatorConditionMode.Equals,
                parameter = $"{ConstVariables.FlagParamPrefix}_{guid}_{i}",
                threshold = flag
            }).ToArray();

            // 侵入経路
            var transitionDuration = PoseTransitionDuration;
            if (pose.beforeAnimationClip)
            {
                var beforeState = layer.stateMachine.AddState("Before_" + pose.Value.ToString());
                beforeState.writeDefaultValues = writeDefault_;
                beforeState.mirrorParameterActive = true;
                beforeState.mirrorParameter = $"{ConstVariables.MirrorParamPrefix}_{guid}";
                beforeState.motion = pose.beforeAnimationClip.MakeLocomotionAnim(
                    pose.tracking.loop, height, speed, guid, rotation, Vector3.zero);

                // 遷移を作成
                var joinTransition = defaultState.MakeTransition(beforeState, false);
                joinTransition.conditions = entryConditions;
                ConfigurePoseTransition(joinTransition, transitionDuration);

                // バイパスの作成
                var bypassTransition = beforeState.MakeTransition(poseState, true);
                bypassTransition.duration = 0.1f;
            }
            else
            {
                // ポーズ同士を Default 経由せず直接クロスフェードさせるため AnyState から遷移します。
                var joinTransition = layer.stateMachine.AddAnyStateTransition(poseState);
                joinTransition.canTransitionToSelf = false;
                joinTransition.hasExitTime = false;
                joinTransition.exitTime = 0f;
                joinTransition.conditions = entryConditions;
                ConfigurePoseTransition(joinTransition, transitionDuration);
            }

            // 脱出経路: ポーズ解除時（Flag==0 / Variation==0）のみ Default（または After）へ戻します。
            if (pose.afterAnimationClip)
            {
                // メインステートの作成
                var afterState = layer.stateMachine.AddState("After_" + pose.Value.ToString());
                afterState.writeDefaultValues = writeDefault_;
                afterState.mirrorParameterActive = true;
                afterState.mirrorParameter = $"{ConstVariables.MirrorParamPrefix}_{guid}";
                afterState.motion = pose.afterAnimationClip.MakeLocomotionAnim(
                    pose.tracking.loop, height, speed, guid, rotation, Vector3.zero);

                // 遷移を作成
                var leftTransition = poseState.MakeTransition(afterState, false);
                leftTransition.conditions = IdleExitConditions(guid);
                ConfigurePoseTransition(leftTransition, transitionDuration);

                // バイパスを作成
                var bypassTransition = afterState.MakeTransition(defaultState, true);
                ConfigurePoseTransition(bypassTransition, Mathf.Max(0.1f, transitionDuration));
            }
            else if (!useAnyStateIdleExit)
            {
                // 遷移を作成
                var leftTransition = poseState.MakeTransition(defaultState, false);
                leftTransition.conditions = IdleExitConditions(guid);
                ConfigurePoseTransition(leftTransition, transitionDuration);
            }
        }
    }
}
