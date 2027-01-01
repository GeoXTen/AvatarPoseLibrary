using System.Collections.Generic;
using com.hhotatea.avatar_pose_library.editor;
using com.hhotatea.avatar_pose_library.model;
using UnityEditor.Animations;
using UnityEngine;
using VRC.SDK3.Avatars.Components;
using VRC.SDKBase;
using TrackingType = com.hhotatea.avatar_pose_library.logic.AnimationLayerBuilder.TrackingType;

namespace com.hhotatea.avatar_pose_library.logic
{
    public static class AnimatorBuilder
    {
        public static AnimatorController BuildTrackingAnimator(AvatarPoseData poseLibrary, bool writeDefault)
        {
            var result = BaseAnimator(poseLibrary, writeDefault);
            var builder = new AnimationLayerBuilder(writeDefault, poseLibrary);

            // フルトラ以外の場合は、アクションレイヤーを無効化する。
            result.AddLayer(builder.ConstantTrackingLayer(TrackingType.Action, $"{ConstVariables.ActionParamPrefix}_{poseLibrary.Guid}", poseLibrary.Guid));
            result.AddLayer(builder.ActiveTrackingLayer(TrackingType.Space, $"{ConstVariables.PoseSpaceParamPrefix}_{poseLibrary.Guid}", poseLibrary.Guid));

            return result;
        }

        public static AnimatorController BuildLocomotionAnimator(AvatarPoseData poseLibrary, bool writeDefault, bool rigHeight)
        {
            var result = BaseAnimator(poseLibrary, writeDefault);
            var builder = new AnimationLayerBuilder(writeDefault, poseLibrary);

            // 高さは、リグがあればリグ側（回らない Transform）で動かします。
            // ポーズのクリップへ焼き込むと、体を回したときに高さの向きも一緒に傾き、
            // 横倒しの状態でスライダーが横方向の移動になってしまいます。
            // リグが無い場合だけ、従来どおりクリップ側で高さを持たせます。
            var height = poseLibrary.enableHeightParam && !rigHeight;

            // レイヤー作成
            if (poseLibrary.enableLocomotionAnimator)
            {
                // Avatar Freeze は各主要ボーンの VRCConstraint（FreezeToWorld）で
                // 押した瞬間の生ポーズ（しゃがみ・伏せ・頭の傾き・手足の上がり等）を直接静止保持するため、
                // Base/Action 側で立ちポーズ上書きレイヤーを挟まない。
                AnimatorControllerLayer layer = new AnimatorControllerLayer
                {
                    name = $"{ConstVariables.MotionAnimatorPrefix}_{poseLibrary.Guid}",
                    defaultWeight = 1f,
                    stateMachine = new AnimatorStateMachine(),
                    blendingMode = AnimatorLayerBlendingMode.Override,
                };
                result.AddLayer(layer);

                // 空のステート（default）
                var defaultState = layer.stateMachine.AddState("Default");
                defaultState.writeDefaultValues = writeDefault;
                defaultState.motion = MotionBuilder.NoneAnimation;

                // リセットへの遷移
                var resetTransition = layer.stateMachine.AddAnyStateTransition(defaultState);
                resetTransition.canTransitionToSelf = false;
                resetTransition.hasExitTime = false;
                resetTransition.hasFixedDuration = true;
                resetTransition.duration = Mathf.Max(0.1f, poseLibrary.poseTransitionDuration);
                resetTransition.conditions = new AnimatorCondition[] {
                    new AnimatorCondition () {
                    mode = AnimatorConditionMode.If,
                    parameter = $"{ConstVariables.ResetParamPrefix}_{poseLibrary.Guid}",
                    }
                };

                bool hasAfterClip = false;
                foreach (var category in poseLibrary.categories)
                {
                    foreach (var pose in category.poses)
                    {
                        if (pose != null && pose.afterAnimationClip != null)
                        {
                            hasAfterClip = true;
                            break;
                        }
                    }
                    if (hasAfterClip) break;
                }

                bool useAnyStateIdleExit = !hasAfterClip;
                if (useAnyStateIdleExit)
                {
                    var idleExitTransition = layer.stateMachine.AddAnyStateTransition(defaultState);
                    idleExitTransition.canTransitionToSelf = false;
                    idleExitTransition.hasExitTime = false;
                    idleExitTransition.exitTime = 0f;
                    idleExitTransition.conditions = AnimationLayerBuilder.BuildIdleExitConditions(poseLibrary);
                    AnimationLayerBuilder.ConfigurePoseTransition(
                        idleExitTransition,
                        Mathf.Max(0f, poseLibrary.poseTransitionDuration));
                }

                // ポーズのレイヤー追加
                foreach (var category in poseLibrary.categories)
                {
                    foreach (var pose in category.poses)
                    {
                        builder.AddLocomotionLayer(pose, layer, defaultState,
                            height, poseLibrary.enableSpeedParam, poseLibrary.enableMirrorParam,
                            // 体の回転はポーズへ焼き込まず、BodyRotationRigBuilder が
                            // アーマチュアの親 Transform を回して合成します。
                            false,
                            poseLibrary.Guid,
                            useAnyStateIdleExit);
                    }
                }
            }

            return result;
        }

        public static AnimatorController BuildFxAnimator(AvatarPoseData poseLibrary, bool writeDefault)
        {
            var result = BaseAnimator(poseLibrary, writeDefault);
            var builder = new AnimationLayerBuilder(writeDefault, poseLibrary);

            // レイヤー作成
            {
                AnimatorControllerLayer layer = new AnimatorControllerLayer
                {
                    name = $"{ConstVariables.ParamAnimatorPrefix}_{poseLibrary.Guid}",
                    defaultWeight = 0f,
                    stateMachine = new AnimatorStateMachine(),
                    blendingMode = AnimatorLayerBlendingMode.Override
                };
                result.AddLayer(layer);

                // 空のステート（default）
                var defaultState = layer.stateMachine.AddState("Default");
                defaultState.writeDefaultValues = writeDefault;
                defaultState.motion = MotionBuilder.NoneAnimation;

                // トラッキングリセット用のステート
                var resetState = layer.stateMachine.AddState("Reset");
                resetState.writeDefaultValues = writeDefault;
                resetState.motion = MotionBuilder.FrameAnimation;
                {
                    var trackingOffParam = resetState.AddSafeParameterDriver();
                    for (int i = 0; i < ConstVariables.PoseFlagCount; i++)
                    {
                        trackingOffParam.parameters.Add(new VRC_AvatarParameterDriver.Parameter()
                        {
                            type = VRC_AvatarParameterDriver.ChangeType.Set,
                            name = $"{ConstVariables.FlagParamPrefix}_{poseLibrary.Guid}_{i}",
                            value = 0
                        });
                    }
                    trackingOffParam.parameters.Add(new VRC_AvatarParameterDriver.Parameter
                    {
                        type = VRC_AvatarParameterDriver.ChangeType.Set,
                        name = $"{ConstVariables.ResetParamPrefix}_{poseLibrary.Guid}",
                        value = 0f,
                    });
                    trackingOffParam.parameters.Add(new VRC_AvatarParameterDriver.Parameter
                    {
                        type = VRC_AvatarParameterDriver.ChangeType.Set,
                        name = $"{ConstVariables.OnPlayParamPrefix}_{poseLibrary.Guid}",
                        value = 0f,
                    });
                }
                // デフォルトへの遷移
                var defaultTransition = resetState.MakeTransition(defaultState, true);

                Dictionary<string, AnimatorState> preResets = new();
                var intParameters = poseLibrary.Parameters;
                var variationParameters = poseLibrary.VariationParameters;

                foreach (var param in intParameters)
                {
                    // 変数リセット用のステート（通常トグル Int）
                    var preResetState = layer.stateMachine.AddState("PreReset" + param);
                    preResetState.writeDefaultValues = writeDefault;
                    preResetState.motion = MotionBuilder.FrameAnimation;
                    {
                        var resetParam = preResetState.AddSafeParameterDriver();
                        resetParam.parameters.Add(new VRC_AvatarParameterDriver.Parameter
                        {
                            type = VRC_AvatarParameterDriver.ChangeType.Set,
                            name = param,
                            value = 0,
                        });
                    }
                    // PreReset は別パラメーターのポーズへ切り替えたときにも通るため、
                    // Flag/OnPlay を 0 に落とさず Default へ戻します。
                    preResetState.MakeTransition(defaultState, true);
                    preResets.Add(param, preResetState);
                }

                foreach (var varParam in variationParameters)
                {
                    // 変数リセット用のステート（カテゴリ別 Variation Slider Float）
                    var preResetState = layer.stateMachine.AddState("PreReset" + varParam);
                    preResetState.writeDefaultValues = writeDefault;
                    preResetState.motion = MotionBuilder.FrameAnimation;
                    {
                        var resetParam = preResetState.AddSafeParameterDriver();
                        resetParam.parameters.Add(new VRC_AvatarParameterDriver.Parameter
                        {
                            type = VRC_AvatarParameterDriver.ChangeType.Set,
                            name = varParam,
                            value = 0f,
                        });
                    }
                    preResetState.MakeTransition(defaultState, true);
                    preResets.Add(varParam, preResetState);
                }

                // すべてのポーズ（トグル Int・Variation Slider Float すべて）が解除され
                // OnPlay が残っているときだけ Reset へ遷移し、Flag/OnPlay を 0 に戻します。
                var idleToReset = defaultState.MakeTransition(resetState, false);
                var idleConditions = new List<AnimatorCondition>
                {
                    new AnimatorCondition
                    {
                        mode = AnimatorConditionMode.Greater,
                        parameter = $"{ConstVariables.OnPlayParamPrefix}_{poseLibrary.Guid}",
                        threshold = 0.5f,
                    }
                };
                foreach (var param in intParameters)
                {
                    idleConditions.Add(new AnimatorCondition
                    {
                        mode = AnimatorConditionMode.Equals,
                        parameter = param,
                        threshold = 0,
                    });
                }
                foreach (var varParam in variationParameters)
                {
                    idleConditions.Add(new AnimatorCondition
                    {
                        mode = AnimatorConditionMode.Less,
                        parameter = varParam,
                        threshold = AnimationLayerBuilder.VariationIdleThreshold,
                    });
                }
                idleToReset.conditions = idleConditions.ToArray();

                // リセットへの遷移
                var resetTransition = layer.stateMachine.AddAnyStateTransition(defaultState);
                resetTransition.canTransitionToSelf = false;
                resetTransition.hasExitTime = false;
                resetTransition.hasFixedDuration = true;
                resetTransition.duration = 0.1f;
                resetTransition.conditions = new AnimatorCondition[] {
                    new AnimatorCondition () {
                    mode = AnimatorConditionMode.If,
                    parameter = $"{ConstVariables.ResetParamPrefix}_{poseLibrary.Guid}",
                    }
                };

                // ポーズのレイヤー追加
                foreach (var category in poseLibrary.categories)
                {
                    foreach (var pose in category.poses)
                    {
                        var paramKey = pose.UseVariationSlider ? pose.VariationParameter : pose.Parameter;
                        builder.AddParamLayer(
                            layer, pose, intParameters, variationParameters, poseLibrary.Guid,
                            defaultState, resetState, preResets[paramKey]);
                    }
                }
            }

            // レイヤー作成
            if (poseLibrary.enableFxAnimator)
            {
                AnimatorControllerLayer layer = new AnimatorControllerLayer
                {
                    name = $"{ConstVariables.FxAnimatorPrefix}_{poseLibrary.Guid}",
                    defaultWeight = 0f,
                    stateMachine = new AnimatorStateMachine(),
                    blendingMode = AnimatorLayerBlendingMode.Override
                };
                result.AddLayer(layer);

                // 空のステート（default）
                var defaultState = layer.stateMachine.AddState("Default");
                defaultState.writeDefaultValues = writeDefault;
                defaultState.motion = MotionBuilder.NoneAnimation;

                // 初期化ステートの作成
                var resetState = layer.stateMachine.AddState("Reset");
                resetState.writeDefaultValues = writeDefault;
                resetState.motion = MotionBuilder.FrameAnimation;
                var trackingOffParam = resetState.AddSafeParameterDriver();
                // Leaving a pose releases IK without erasing the menu selections.
                var release = poseLibrary.enableTrackingParam
                    ? new[] { ConstVariables.TrackingActiveParamPrefix }
                    : new[] {
                        ConstVariables.HeadParamPrefix,
                        ConstVariables.ArmParamPrefix,
                        ConstVariables.FootParamPrefix,
                        ConstVariables.FingerParamPrefix,
                        ConstVariables.BaseParamPrefix
                    };
                foreach (var prefix in release)
                {
                    trackingOffParam.parameters.Add(new VRC_AvatarParameterDriver.Parameter
                    {
                        type = VRC_AvatarParameterDriver.ChangeType.Set,
                        name = $"{prefix}_{poseLibrary.Guid}",
                        value = 0f,
                    });
                }
                trackingOffParam.parameters.Add(new VRC_AvatarParameterDriver.Parameter
                {
                    type = VRC_AvatarParameterDriver.ChangeType.Set,
                    name = $"{ConstVariables.ActionParamPrefix}_{poseLibrary.Guid}",
                    value = 0f,
                });
                var actionOff = resetState.AddSafeStateMachineBehaviour<VRCPlayableLayerControl>();
                actionOff.layer = VRC_PlayableLayerControl.BlendableLayer.Action;
                actionOff.goalWeight = 0f;
                actionOff.blendDuration = Mathf.Max(0f, poseLibrary.poseTransitionDuration);

                // デフォルトへの遷移
                var leftTransition = resetState.MakeTransition(defaultState, true);

                // リセットへの遷移
                var resetTransition = layer.stateMachine.AddAnyStateTransition(defaultState);
                resetTransition.canTransitionToSelf = false;
                resetTransition.hasExitTime = false;
                resetTransition.hasFixedDuration = true;
                resetTransition.duration = Mathf.Max(0.1f, poseLibrary.poseTransitionDuration);
                resetTransition.conditions = new AnimatorCondition[] {
                    new AnimatorCondition () {
                    mode = AnimatorConditionMode.If,
                    parameter = $"{ConstVariables.ResetParamPrefix}_{poseLibrary.Guid}",
                    }
                };

                // ポーズのレイヤー追加
                foreach (var category in poseLibrary.categories)
                {
                    foreach (var pose in category.poses)
                    {
                        builder.AddFxLayer(pose, layer,
                            defaultState, resetState,
                            poseLibrary.Guid);
                    }
                }

                // Keep the pose FX layer at index 1 for the face layer control.
                if (poseLibrary.enableTrackingParam)
                {
                    result.AddParameter($"{ConstVariables.TrackingReadyParamPrefix}_{poseLibrary.Guid}", AnimatorControllerParameterType.Bool);
                    result.AddParameter($"{ConstVariables.TrackingActiveParamPrefix}_{poseLibrary.Guid}", AnimatorControllerParameterType.Bool);
                    result.AddLayer(builder.TrackingDefaultsLayer());
                }
            }

            // その他の変数レイヤー
            void AddTracking(TrackingType type, string prefix)
            {
                var param = $"{prefix}_{poseLibrary.Guid}";
                if (poseLibrary.enableTrackingParam && poseLibrary.enableFxAnimator)
                    result.AddLayer(builder.ActiveTrackingLayer(type, param, poseLibrary.Guid, ConstVariables.TrackingActiveParamPrefix));
                else if (type == TrackingType.Face)
                    result.AddLayer(builder.ActiveTrackingLayer(type, param, poseLibrary.Guid));
                else
                    result.AddLayer(builder.ConstantTrackingLayer(type, param, poseLibrary.Guid));
            }
            AddTracking(TrackingType.Base, ConstVariables.BaseParamPrefix);
            AddTracking(TrackingType.Head, ConstVariables.HeadParamPrefix);
            AddTracking(TrackingType.Arm, ConstVariables.ArmParamPrefix);
            AddTracking(TrackingType.Foot, ConstVariables.FootParamPrefix);
            AddTracking(TrackingType.Finger, ConstVariables.FingerParamPrefix);
            AddTracking(TrackingType.Face, ConstVariables.FaceParamPrefix);
            result.AddLayer(builder.ConstantTrackingLayer(TrackingType.Mirror, $"{ConstVariables.MirrorParamPrefix}_{poseLibrary.Guid}", poseLibrary.Guid));
            result.AddLayer(builder.ResetLayer($"{ConstVariables.ResetParamPrefix}_{poseLibrary.Guid}", poseLibrary));

            if (poseLibrary.UseBodyRotationParam)
            {
                // 回転ラジアル専用のリセット。ポーズ選択を維持したまま傾きだけを戻します。
                result.AddLayer(builder.BodyRotationResetLayer(
                    $"{ConstVariables.BodyRotationResetParamPrefix}_{poseLibrary.Guid}", poseLibrary));

                // 回転中だけ IK を切り、ポーズの姿勢がそのまま出るようにします。
                // IK が有効なままだと、傾きが 90 度を超えたあたりで解が反転し、
                // 体が一瞬別の向きへ飛んでから戻る（スナップする）ように見えます。
                result.AddLayer(builder.BodyRotationTrackingLayer(
                    $"{ConstVariables.BodyRotationTrackingLayerPrefix}_{poseLibrary.Guid}", poseLibrary));
            }

            if (poseLibrary.EnableAudioMode)
            {
                result.AddLayer(
                    builder.AudioVolumeLayer(
                        $"{ConstVariables.AudioParamPrefix}_{poseLibrary.Guid}",
                        $"{ConstVariables.AudioParamPrefix}_{poseLibrary.Guid}",
                        DynamicVariables.Settings.audioVolume));
            }

            if (poseLibrary.UseAvatarFreeze)
            {
                result.AddLayer(builder.AvatarFreezeTrackingLayer(
                    $"{ConstVariables.AvatarFreezeTrackingLayerPrefix}_{poseLibrary.Guid}",
                    poseLibrary));
            }

            return result;
        }

        static AnimatorController BaseAnimator(AvatarPoseData poseLibrary, bool writeDefault)
        {
            var result = new AnimatorController();
            /*result.AddLayer(new AnimatorControllerLayer
            {
                name = "null",
                stateMachine = new AnimatorStateMachine(),
            });*/

            var heightParam = new AnimatorControllerParameter
            {
                name = $"{ConstVariables.HeightParamPrefix}_{poseLibrary.Guid}",
                type = AnimatorControllerParameterType.Float,
                defaultFloat = 0.5f,
            };
            result.AddParameter(heightParam);

            var speedParam = new AnimatorControllerParameter
            {
                name = $"{ConstVariables.SpeedParamPrefix}_{poseLibrary.Guid}",
                type = AnimatorControllerParameterType.Float,
                defaultFloat = 0.5f,
            };
            result.AddParameter(speedParam);

            var volumeParam = new AnimatorControllerParameter
            {
                name = $"{ConstVariables.AudioParamPrefix}_{poseLibrary.Guid}",
                type = AnimatorControllerParameterType.Float,
                defaultFloat = 1.0f,
            };
            result.AddParameter(volumeParam);

            var mirrorParam = new AnimatorControllerParameter
            {
                name = $"{ConstVariables.MirrorParamPrefix}_{poseLibrary.Guid}",
                type = AnimatorControllerParameterType.Bool,
                defaultBool = false,
            };
            result.AddParameter(mirrorParam);

            var mirrorCycleOffsetParam = new AnimatorControllerParameter
            {
                name = $"{ConstVariables.MirrorCycleOffsetParamPrefix}_{poseLibrary.Guid}",
                type = AnimatorControllerParameterType.Float,
                defaultFloat = 0f,
            };
            result.AddParameter(mirrorCycleOffsetParam);

            if (poseLibrary.UseBodyRotationParam)
            {
                // ラジアルのブレンドツリーはコントローラー側のパラメーター名を参照するため、
                // 式パラメーターに登録するだけでは足りません。アニメーターにも同じ名前で
                // 登録しない場合、Unity はその名前を 0 として評価し、既定値とずれます。
                foreach (var axis in ConstVariables.BodyRotationAxes)
                {
                    result.AddParameter(new AnimatorControllerParameter
                    {
                        name = $"{axis.ParameterPrefix}_{poseLibrary.Guid}",
                        type = AnimatorControllerParameterType.Float,
                        // 0 = 無回転。式パラメーターの既定値と必ず同じ値にしてください。
                        // X/Z は 0、Y は 0.5 になります（ConstVariables.BodyRotationAxis 参照）。
                        defaultFloat = axis.NeutralValue,
                    });
                }

                // 「Reset Rotation」メニュー用のトリガー。
                result.AddParameter(
                    $"{ConstVariables.BodyRotationResetParamPrefix}_{poseLibrary.Guid}",
                    AnimatorControllerParameterType.Bool);
            }

            if (poseLibrary.UseAvatarFreeze)
            {
                result.AddParameter(new AnimatorControllerParameter
                {
                    name = $"{ConstVariables.AvatarFreezeParamPrefix}_{poseLibrary.Guid}",
                    type = AnimatorControllerParameterType.Bool,
                    defaultBool = false,
                });
                // VRChat 組み込みパラメーター（同期コスト 0 bit）:
                // Crouch / Prone 中の視点空間・脚トラッキング保護に使用します。
                result.AddParameter(new AnimatorControllerParameter
                {
                    name = "Upright",
                    type = AnimatorControllerParameterType.Float,
                    defaultFloat = 1f,
                });
                result.AddParameter(new AnimatorControllerParameter
                {
                    name = "TrackingType",
                    type = AnimatorControllerParameterType.Int,
                    defaultInt = 0,
                });
            }

            foreach (var param in poseLibrary.Parameters)
            {
                // パラメーター追加（通常トグル Int）
                result.AddParameter(param, AnimatorControllerParameterType.Int);
            }

            foreach (var varParam in poseLibrary.VariationParameters)
            {
                // パラメーター追加（カテゴリ別 Variation Slider Float）
                result.AddParameter(varParam, AnimatorControllerParameterType.Float);
            }

            // Tracking制御ノード
            // 高さゲートのブレンドツリーがブレンドパラメーターとして参照するため Float にします。
            result.AddParameter($"{ConstVariables.OnPlayParamPrefix}_{poseLibrary.Guid}", AnimatorControllerParameterType.Float);
            result.AddParameter($"{ConstVariables.BaseParamPrefix}_{poseLibrary.Guid}", AnimatorControllerParameterType.Bool);
            result.AddParameter($"{ConstVariables.HeadParamPrefix}_{poseLibrary.Guid}", AnimatorControllerParameterType.Bool);
            result.AddParameter($"{ConstVariables.ArmParamPrefix}_{poseLibrary.Guid}", AnimatorControllerParameterType.Bool);
            result.AddParameter($"{ConstVariables.FootParamPrefix}_{poseLibrary.Guid}", AnimatorControllerParameterType.Bool);
            result.AddParameter($"{ConstVariables.FingerParamPrefix}_{poseLibrary.Guid}", AnimatorControllerParameterType.Bool);
            result.AddParameter($"{ConstVariables.FaceParamPrefix}_{poseLibrary.Guid}", AnimatorControllerParameterType.Bool);
            result.AddParameter($"{ConstVariables.ResetParamPrefix}_{poseLibrary.Guid}", AnimatorControllerParameterType.Bool);
            result.AddParameter($"{ConstVariables.ActionParamPrefix}_{poseLibrary.Guid}", AnimatorControllerParameterType.Bool);
            result.AddParameter($"{ConstVariables.PoseSpaceParamPrefix}_{poseLibrary.Guid}", AnimatorControllerParameterType.Bool);
            result.AddParameter($"{ConstVariables.DummyParamPrefix}_{poseLibrary.Guid}", AnimatorControllerParameterType.Bool);
            result.AddParameter($"{ConstVariables.HeightUpdateParamPrefix}_{poseLibrary.Guid}", AnimatorControllerParameterType.Bool);

            for (int i = 0; i < ConstVariables.PoseFlagCount; i++)
            {
                result.AddParameter($"{ConstVariables.FlagParamPrefix}_{poseLibrary.Guid}_{i}", AnimatorControllerParameterType.Int);
            }

            return result;
        }
    }
}
