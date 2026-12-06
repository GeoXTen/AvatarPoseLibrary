using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;
using VRC.SDK3.Avatars.ScriptableObjects;

namespace com.hhotatea.avatar_pose_library.model
{
    [Serializable]
    public class TrackingSetting
    {
        public bool head = true;
        public bool arm = true;
        public bool foot = true;
        public bool finger = true;
        public bool locomotion = true;
        public bool fx = true;
        public float motionSpeed = 1f;
        public bool loop = true;
    }

    [Serializable]
    public class PoseEntry
    {
        public string name;
        public bool autoThumbnail;
        public Texture2D thumbnail;
        public AnimationClip beforeAnimationClip;
        public AnimationClip afterAnimationClip;
        public AnimationClip animationClip;
        public AudioClip audioClip;
        public VRCExpressionsMenu target;

        // このポーズの再生中に適用するトラッキング設定。
        public TrackingSetting tracking = new TrackingSetting();

        // AnimatorとExpression Menuの生成処理で使用する値。
        public string Parameter { get; set; }
        public int Value { get; set; }
        public int Index { get; set; }

        // Variation Slider を使用するカテゴリに属する場合のパラメーター名とカテゴリ内位置。
        public string VariationParameter { get; set; }
        public int VariationIndex { get; set; }
        public int VariationCount { get; set; }
        public bool UseVariationSlider => !string.IsNullOrEmpty(VariationParameter);

        public string GetDisplayName(string defaultName)
        {
            if (!string.IsNullOrEmpty(name)) return name;
            return animationClip ? animationClip.name : defaultName ?? string.Empty;
        }

        /// <summary>ポーズのインデックスをAnimatorで扱える8ビット単位のフラグに分割します。</summary>
        public int[] GetAnimatorFlag()
        {
            return new[]
            {
                Index & 0xFF,
                (Index >> 8) & 0xFF,
            };
        }
    }

    [Serializable]
    public class PoseCategory
    {
        public string name;
        public Texture2D thumbnail;
        public List<PoseEntry> poses = new List<PoseEntry>();
        public VRCExpressionsMenu target;

        // Enable Variation Slider が有効なとき、このカテゴリをラジアルスライダーにするか（false なら通常のトグル一覧）。
        public bool useVariationSlider = true;

        // このカテゴリ内のポーズで共有する生成済みパラメーター名。
        public string Parameter { get; set; }

        // Variation Slider 使用時にこのカテゴリへ割り当てられる Float パラメーター名。
        public string VariationParameter { get; set; }
    }

    [Serializable]
    public class AvatarPoseData
    {
        public string name = "";
        public Texture2D thumbnail;
        public List<PoseCategory> categories = new List<PoseCategory>();
        public bool enableHeightParam = true;
        public bool enableSpeedParam = true;
        public bool enableMirrorParam = true;
        public bool enableTrackingParam = true;
        public bool enableDeepSync = true;
        public bool enablePoseSpace = true;
        public bool enableUseCache;
        public bool enableAutoResetAnim = true;
        public bool enableLocomotionAnimator = true;
        public bool enableFxAnimator = true;
        public bool suppressAdditiveAnimator = true;
        public bool enableVariationSlider;

        // ポーズ全体の回転を VRChat メニューのラジアルで調整できるようにする。
        // 回転はポーズへ焼き込まず、アーマチュアの親に挟んだ Transform を
        // 実行時に回して合成するため（BodyRotationRigBuilder 参照）、
        // クリップ数はポーズ数に依存しません。
        public bool enableBodyRotationParam;

        // アバター全体をワールド空間に固定（Avatar Freeze / Decoy Clone）する設定メニューを有効にする。
        public bool enableAvatarFreeze = true;

        // 途中参加プレイヤー（Late Joiner）にも Avatar Freeze のワールド座標・向きを同期する（+12 synced bits）。
        public bool enableFreezeLateJoinSync;

        // ポーズの切り替え・開始・終了時のブレンド時間（秒）。0 で即時切り替え。
        public float poseTransitionDuration = 0.35f;

        public string parameterOverride = "";

        [Tooltip("Throws a test exception during the APL build pipeline.")]
        public bool debugForceBuildError;

        public VRCExpressionsMenu target;
        public VRCExpressionsMenu settings;
        public WriteDefaultType writeDefaultType = WriteDefaultType.MatchAvatar;

        // ビルド時に生成する値のため、Unityのシリアライズ対象には含めません。
        public string Guid { get; set; }

        public List<string> Parameters => Categories
            .SelectMany(category => category.poses ?? Enumerable.Empty<PoseEntry>())
            .Select(pose => pose?.Parameter)
            .Where(parameter => !string.IsNullOrEmpty(parameter))
            .Distinct()
            .ToList();

        public List<string> VariationParameters => Categories
            .Select(category => category.VariationParameter)
            .Where(parameter => !string.IsNullOrEmpty(parameter))
            .Distinct()
            .ToList();

        public int PoseCount => Categories.Sum(category => category.poses?.Count ?? 0);

        public bool EnableAudioMode => Categories
            .Any(category => category.poses?.Any(pose => pose?.audioClip != null) == true);

        private IEnumerable<PoseCategory> Categories =>
            categories?.Where(category => category != null) ?? Enumerable.Empty<PoseCategory>();

        /// <summary>安定したIDと各ポーズのAnimator用の値を再生成します。</summary>
        public AvatarPoseData UpdateParameter()
        {
            Guid = string.IsNullOrWhiteSpace(parameterOverride)
                ? ToHash()
                : parameterOverride;
            var value = ConstVariables.MaxAnimationState + 1;
            var poseIndex = 1;
            var parameterName = "";
            var categoryIndex = 0;

            foreach (var category in Categories)
            {
                var poses = (category.poses ?? Enumerable.Empty<PoseEntry>())
                    .Where(pose => pose != null)
                    .ToList();
                bool catUsesVariation = enableVariationSlider && category.useVariationSlider && poses.Count > 0;
                category.VariationParameter = catUsesVariation
                    ? $"{ConstVariables.VariationParamPrefix}_{Guid}_{categoryIndex}"
                    : null;

                int variationIdx = 0;
                foreach (var pose in poses)
                {
                    if (catUsesVariation)
                    {
                        pose.Parameter = null;
                        pose.VariationParameter = category.VariationParameter;
                        pose.VariationIndex = variationIdx++;
                        pose.VariationCount = poses.Count;
                        pose.Value = poseIndex;
                        pose.Index = poseIndex++;
                    }
                    else
                    {
                        pose.VariationParameter = null;
                        pose.VariationIndex = 0;
                        pose.VariationCount = 0;

                        if (value > ConstVariables.MaxAnimationState)
                        {
                            parameterName = $"AnimPose_{Guid}_{poseIndex}";
                            value = 1;
                        }

                        pose.Parameter = parameterName;
                        pose.Value = value++;
                        pose.Index = poseIndex++;
                    }
                }

                categoryIndex++;
            }

            return this;
        }

        /// <summary>
        /// 明示的なExpression Menuが指定されていない同名のデータを統合します。
        /// </summary>
        public static List<AvatarPoseData> Combine(AvatarPoseData[] data)
        {
            if (data == null)
            {
                return new List<AvatarPoseData>();
            }

            var sources = data.Where(item => item != null).ToArray();
            var result = new List<AvatarPoseData>();

            foreach (var libraryName in sources.Select(item => item.name).Distinct())
            {
                var combined = new AvatarPoseData { name = libraryName };
                var hasSettings = false;

                foreach (var source in sources)
                {
                    if (source.name != libraryName || source.target != null)
                    {
                        continue;
                    }

                    if (!hasSettings)
                    {
                        combined.CopySettingsFrom(source);
                        hasSettings = true;
                    }

                    if (string.IsNullOrWhiteSpace(combined.parameterOverride) &&
                        !string.IsNullOrWhiteSpace(source.parameterOverride))
                    {
                        combined.parameterOverride = source.parameterOverride;
                    }

                    combined.categories.AddRange(source.categories ?? Enumerable.Empty<PoseCategory>());
                }

                if (combined.categories.Count > 0)
                {
                    result.Add(combined.UpdateParameter());
                }
            }

            foreach (var source in sources.Where(item => item.target != null))
            {
                result.Add(source.UpdateParameter());
            }

            return result;
        }

        private void CopySettingsFrom(AvatarPoseData source)
        {
            thumbnail = source.thumbnail;
            enableHeightParam = source.enableHeightParam;
            enableSpeedParam = source.enableSpeedParam;
            enableMirrorParam = source.enableMirrorParam;
            enableTrackingParam = source.enableTrackingParam;
            enableDeepSync = source.enableDeepSync;
            enablePoseSpace = source.enablePoseSpace;
            enableUseCache = source.enableUseCache;
            enableAutoResetAnim = source.enableAutoResetAnim;
            writeDefaultType = source.writeDefaultType;
            enableLocomotionAnimator = source.enableLocomotionAnimator;
            enableFxAnimator = source.enableFxAnimator;
            suppressAdditiveAnimator = source.suppressAdditiveAnimator;
            enableVariationSlider = source.enableVariationSlider;
            enableBodyRotationParam = source.enableBodyRotationParam;
            enableAvatarFreeze = source.enableAvatarFreeze;
            enableFreezeLateJoinSync = source.enableFreezeLateJoinSync;
            poseTransitionDuration = source.poseTransitionDuration;
            parameterOverride = source.parameterOverride;
        }

        /// <summary>
        /// ランタイム回転ラジアルを生成するかどうかを返します。
        /// ポーズ側に回転の初期値を持たせないため、ラジアルの 0% が常に無補正になります。
        /// </summary>
        public bool UseBodyRotationParam =>
            enableBodyRotationParam &&
            enableLocomotionAnimator;

        /// <summary>
        /// ワールド固定（Avatar Freeze / Decoy Clone）機能を有効にするかどうかを返します。
        /// VRCParentConstraint の FreezeToWorld を FX アニメーターで切り替えるため、
        /// FX アニメーターが有効なときだけ使用します。
        /// </summary>
        public bool UseAvatarFreeze =>
            enableAvatarFreeze &&
            enableFxAnimator;

        /// <summary>
        /// Avatar Freeze のワールド座標・向きを途中参加プレイヤー（Late Joiner）へ同期するかどうか。
        /// 12 bit の同期パラメーター（Int x1 + Bool x4）を使用し、±512m 範囲を約 1cm 精度で復元します。
        /// </summary>
        public bool UseFreezeLateJoinSync =>
            UseAvatarFreeze &&
            enableFreezeLateJoinSync;

        /// <summary>生成アセット名とキャッシュキーに使用する短いコンテンツハッシュを返します。</summary>
        public string ToHash()
        {
#if UNITY_EDITOR
            var json = UnityEditor.EditorJsonUtility.ToJson(this, false);
#else
            var json = JsonUtility.ToJson(this, false);
#endif
            using var sha = SHA256.Create();
            var bytes = sha.ComputeHash(Encoding.UTF8.GetBytes(json ?? ""));
            var hash = new StringBuilder(bytes.Length * 2);
            foreach (var value in bytes)
            {
                hash.Append(value.ToString("x2"));
            }

            return hash.ToString(0, ConstVariables.HashLong);
        }
    }

    public enum WriteDefaultType
    {
        MatchAvatar,
        OverrideTrue,
        OverrideFalse
    }
}
