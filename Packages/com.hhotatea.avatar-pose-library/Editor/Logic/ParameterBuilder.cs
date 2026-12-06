using com.hhotatea.avatar_pose_library.model;
using nadena.dev.modular_avatar.core;
using UnityEngine;

namespace com.hhotatea.avatar_pose_library.logic
{
    public static class ParameterBuilder
    {
        public static GameObject BuildPoseParameter(AvatarPoseData library)
        {
            var result = new GameObject("");
            var parameters = result.AddComponent<ModularAvatarParameters>();

            // カテゴリごとの Variation Slider 用 Float と通常トグル用 Int はすべて localOnly とし、
            // AnimPoseParam が同期済みの AnimPoseFlag_{guid}_{0,1} へ集約することで
            // スライダー数が増えても VRChat 同期パラメーターのビット消費を増やしません。
            foreach (var varParam in library.VariationParameters)
            {
                AddParameter(
                    parameters,
                    varParam,
                    ParameterSyncType.Float,
                    true,
                    0f,
                    false);
            }

            foreach (var parameter in library.Parameters)
            {
                AddParameter(parameters, parameter, ParameterSyncType.Int, true);
            }

            for (var index = 0; index < ConstVariables.PoseFlagCount; index++)
            {
                AddParameter(
                    parameters,
                    $"{ConstVariables.FlagParamPrefix}_{library.Guid}_{index}",
                    ParameterSyncType.Int,
                    library.PoseCount < 1 << index * 8);
            }

            if (library.enableHeightParam)
            {
                // ポーズの選択状態によらず高さを適用するため、保存はしません。
                // 保存すると、ポーズを選んでいない状態で前回の値が復元され、
                // アバターが浮いたまま表示されてしまいます。
                AddParameter(
                    parameters,
                    Name(ConstVariables.HeightParamPrefix, library.Guid),
                    ParameterSyncType.Float,
                    false,
                    0.5f,
                    false);
            }

            if (library.enableSpeedParam)
            {
                AddParameter(
                    parameters,
                    Name(ConstVariables.SpeedParamPrefix, library.Guid),
                    ParameterSyncType.Float,
                    false,
                    0.5f);
            }

            if (library.UseBodyRotationParam)
            {
                // 無回転の値は軸ごとに違うため、ConstVariables の定義から引きます
                // （X/Z は 0、Y は 0.5）。式パラメーターの並び順は従来どおり X → Y → Z です。
                foreach (var axis in new[]
                         {
                             ConstVariables.BodyRotationAxisX,
                             ConstVariables.BodyRotationAxisY,
                             ConstVariables.BodyRotationAxisZ,
                         })
                {
                    AddParameter(
                        parameters,
                        Name(axis.ParameterPrefix, library.Guid),
                        ParameterSyncType.Float,
                        false,
                        axis.NeutralValue,
                        true);
                }
                // ラジアルを無回転へ戻すためのトリガー。既存の Reset と同じくローカル専用ですが、
                // ドライバーが書き換える回転値そのものは同期されるため全員の表示が揃います。
                AddParameter(
                    parameters,
                    Name(ConstVariables.BodyRotationResetParamPrefix, library.Guid),
                    ParameterSyncType.Bool,
                    true);
            }

            AddParameter(parameters, Name(ConstVariables.BaseParamPrefix, library.Guid), ParameterSyncType.Bool, true);
            AddParameter(parameters, Name(ConstVariables.HeadParamPrefix, library.Guid), ParameterSyncType.Bool, true);
            AddParameter(parameters, Name(ConstVariables.ArmParamPrefix, library.Guid), ParameterSyncType.Bool, true);
            AddParameter(parameters, Name(ConstVariables.FootParamPrefix, library.Guid), ParameterSyncType.Bool, true);
            AddParameter(
                parameters,
                Name(ConstVariables.FingerParamPrefix, library.Guid),
                ParameterSyncType.Bool,
                !library.enableDeepSync);
            AddParameter(
                parameters,
                Name(ConstVariables.FaceParamPrefix, library.Guid),
                ParameterSyncType.Bool,
                !library.enableFxAnimator || !library.enableDeepSync);
            AddParameter(
                parameters,
                Name(ConstVariables.ActionParamPrefix, library.Guid),
                ParameterSyncType.Bool,
                !library.enableDeepSync);
            AddParameter(parameters, Name(ConstVariables.ResetParamPrefix, library.Guid), ParameterSyncType.Bool, true);

            if (library.enableMirrorParam)
            {
                AddParameter(
                    parameters,
                    Name(ConstVariables.MirrorParamPrefix, library.Guid),
                    ParameterSyncType.Bool,
                    false,
                    saved: true);
                AddParameter(
                    parameters,
                    Name(ConstVariables.MirrorCycleOffsetParamPrefix, library.Guid),
                    ParameterSyncType.Float,
                    true);
            }

            if (library.UseAvatarFreeze)
            {
                // ワールド固定（Avatar Freeze / Decoy Clone）は他プレイヤーにも同じ位置で静止させるため
                // 同期 Bool（1 bit）とし、ワールド移動時に固まったままにならないよう saved = false にします。
                AddParameter(
                    parameters,
                    Name(ConstVariables.AvatarFreezeParamPrefix, library.Guid),
                    ParameterSyncType.Bool,
                    false,
                    0f,
                    false);

                if (library.UseFreezeLateJoinSync)
                {
                    // Late-Joiner World-Origin Sync: 12 synced bits total (1 Int [8] + 4 Bools [4]), unsaved.
                    AddParameter(
                        parameters,
                        Name(ConstVariables.AvatarFreezeWSValParamPrefix, library.Guid),
                        ParameterSyncType.Int,
                        false,
                        0f,
                        false);
                    AddParameter(
                        parameters,
                        Name(ConstVariables.AvatarFreezeWSCh0ParamPrefix, library.Guid),
                        ParameterSyncType.Bool,
                        false,
                        0f,
                        false);
                    AddParameter(
                        parameters,
                        Name(ConstVariables.AvatarFreezeWSCh1ParamPrefix, library.Guid),
                        ParameterSyncType.Bool,
                        false,
                        0f,
                        false);
                    AddParameter(
                        parameters,
                        Name(ConstVariables.AvatarFreezeWSCh2ParamPrefix, library.Guid),
                        ParameterSyncType.Bool,
                        false,
                        0f,
                        false);
                    AddParameter(
                        parameters,
                        Name(ConstVariables.AvatarFreezeWSValidParamPrefix, library.Guid),
                        ParameterSyncType.Bool,
                        false,
                        0f,
                        false);

                    // Local-only helper parameters (0 synced bits):
                    // Contact proximity readouts (shared per avatar), decoded coarse/fine/yaw floats,
                    // TX cache ints, RX channel receipt flags, and role classifier flags.
                    AddParameter(parameters, ConstVariables.AvatarFreezeWSProxXParam, ParameterSyncType.Float, true, 0f, false);
                    AddParameter(parameters, ConstVariables.AvatarFreezeWSProxYParam, ParameterSyncType.Float, true, 0f, false);
                    AddParameter(parameters, ConstVariables.AvatarFreezeWSProxZParam, ParameterSyncType.Float, true, 0f, false);

                    AddParameter(parameters, FreezeLateJoinSyncBuilder.AlwaysOneParam(library.Guid), ParameterSyncType.Float, true, 1f, false);
                    AddParameter(parameters, FreezeLateJoinSyncBuilder.SawUnfrozenParam(library.Guid), ParameterSyncType.Bool, true, 0f, false);
                    AddParameter(parameters, FreezeLateJoinSyncBuilder.ReadyParam(library.Guid), ParameterSyncType.Bool, true, 0f, false);

                    for (var ch = 0; ch < FreezeLateJoinSyncBuilder.ChannelCount; ch++)
                    {
                        AddParameter(
                            parameters,
                            FreezeLateJoinSyncBuilder.DecodedFloatParam(library.Guid, ch),
                            ParameterSyncType.Float,
                            true,
                            FreezeLateJoinSyncBuilder.DecodedFloatDefault(ch),
                            false);
                        AddParameter(
                            parameters,
                            FreezeLateJoinSyncBuilder.CacheIntParam(library.Guid, ch),
                            ParameterSyncType.Int,
                            true,
                            0f,
                            false);
                        AddParameter(
                            parameters,
                            FreezeLateJoinSyncBuilder.GotBoolParam(library.Guid, ch),
                            ParameterSyncType.Bool,
                            true,
                            0f,
                            false);
                    }
                }
            }

            if (library.enablePoseSpace)
            {
                AddParameter(
                    parameters,
                    Name(ConstVariables.PoseSpaceParamPrefix, library.Guid),
                    ParameterSyncType.Bool,
                    true,
                    1f,
                    true);
            }

            if (library.EnableAudioMode)
            {
                AddParameter(
                    parameters,
                    Name(ConstVariables.AudioParamPrefix, library.Guid),
                    ParameterSyncType.Float,
                    false,
                    1f,
                    true);
            }

            // 生成したAnimatorレイヤー間の連携に使用する実行時専用パラメーター。
            AddParameter(
                parameters,
                Name(ConstVariables.OnPlayParamPrefix, library.Guid),
                ParameterSyncType.Float,
                !library.enableDeepSync);
            AddParameter(
                parameters,
                Name(ConstVariables.HeightUpdateParamPrefix, library.Guid),
                ParameterSyncType.Bool,
                true);

            return result;
        }

        private static void AddParameter(
            ModularAvatarParameters parameters,
            string name,
            ParameterSyncType syncType,
            bool localOnly,
            float defaultValue = 0f,
            bool saved = false)
        {
            parameters.parameters.Add(new ParameterConfig
            {
                nameOrPrefix = name,
                syncType = syncType,
                localOnly = localOnly,
                defaultValue = defaultValue,
                saved = saved,
            });
        }

        private static string Name(string prefix, string guid)
        {
            return $"{prefix}_{guid}";
        }
    }
}
