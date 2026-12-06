using System.Collections.Generic;
using UnityEngine;
using VRC.SDK3.Dynamics.Constraint.Components;

namespace com.hhotatea.avatar_pose_library.component
{
    /// <summary>
    /// Play モード専用のプレビュー補助コンポーネント。
    ///
    /// Unity の Play モードでは VRChat の制約（VRCRotationConstraint /
    /// VRCPositionConstraint / VRCParentConstraint）が評価されません。
    /// そのため体の回転リグやワールド固定（Avatar Freeze：Armature ＋ 各主要ボーンの
    /// ライブポーズスナップショット）の挙動を LateUpdate で再現し、
    /// エディター上でもそのまま確認できるようにします。
    /// VRChat SDK のビルド（アップロード）では追加されません。
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("")]
    public sealed class APLBodyRotationPreviewDriver : MonoBehaviour
    {
        /// <summary>回される側（アーマチュア）。アバタールートからの相対パス。</summary>
        public string armaturePath;

        /// <summary>回転のソース（鎖の末端 Z）。アバタールートからの相対パス。</summary>
        public string sourcePath;

        /// <summary>位置のソース（鎖の末端 Offset）。アバタールートからの相対パス。</summary>
        public string offsetPath;

        /// <summary>ワールド固定アンカー（AnimPoseFreezeAnchor）。空なら未使用。</summary>
        public string freezeAnchorPath;

        /// <summary>
        /// 制約に渡している回転オフセット（オイラー角）。
        /// 無回転のときに元の姿勢へ戻るよう、リグを作った時点で測った値です。
        /// </summary>
        public Vector3 rotationOffsetEuler;

        private sealed class FrozenBoneEntry
        {
            public VRC.Dynamics.VRCConstraintBase Constraint;
            public Transform Target;
            public bool FreezePosition;
            public bool WasFrozen;
            public Vector3 FrozenWorldPos;
            public Quaternion FrozenWorldRot = Quaternion.identity;
        }

        private Transform _armature;
        private Transform _source;
        private Transform _offset;
        private Transform _freezeAnchor;
        private VRCParentConstraint _freezeConstraint;
        private readonly List<FrozenBoneEntry> _boneEntries = new List<FrozenBoneEntry>();

        private bool _wasFrozen;
        private Vector3 _frozenWorldPosition;
        private Quaternion _frozenWorldRotation = Quaternion.identity;

        private void Resolve()
        {
            _armature = string.IsNullOrEmpty(armaturePath) ? null : transform.Find(armaturePath);
            _source = string.IsNullOrEmpty(sourcePath) ? null : transform.Find(sourcePath);
            _offset = string.IsNullOrEmpty(offsetPath) ? null : transform.Find(offsetPath);
            _freezeAnchor = string.IsNullOrEmpty(freezeAnchorPath) ? null : transform.Find(freezeAnchorPath);
            _freezeConstraint = _freezeAnchor != null ? _freezeAnchor.GetComponent<VRCParentConstraint>() : null;

            _boneEntries.Clear();
            if (_freezeAnchor != null)
            {
                for (int i = 0; i < _freezeAnchor.childCount; i++)
                {
                    var child = _freezeAnchor.GetChild(i);
                    if (child == null) continue;

                    var pc = child.GetComponent<VRCParentConstraint>();
                    if (pc != null && pc.TargetTransform != null)
                    {
                        _boneEntries.Add(new FrozenBoneEntry
                        {
                            Constraint = pc,
                            Target = pc.TargetTransform,
                            FreezePosition = true,
                        });
                        continue;
                    }

                    var rc = child.GetComponent<VRCRotationConstraint>();
                    if (rc != null && rc.TargetTransform != null)
                    {
                        _boneEntries.Add(new FrozenBoneEntry
                        {
                            Constraint = rc,
                            Target = rc.TargetTransform,
                            FreezePosition = false,
                        });
                    }
                }
            }
        }

        private void LateUpdate()
        {
            if (_armature == null || _source == null || _offset == null)
            {
                Resolve();
            }
            if (_armature == null || _source == null || _offset == null)
            {
                return;
            }

            if (_freezeAnchor != null)
            {
                if (_freezeConstraint == null)
                {
                    _freezeConstraint = _freezeAnchor.GetComponent<VRCParentConstraint>();
                }

                bool isFrozen = _freezeConstraint != null &&
                                _freezeConstraint.enabled &&
                                _freezeConstraint.IsActive &&
                                _freezeConstraint.FreezeToWorld;

                if (isFrozen)
                {
                    if (!_wasFrozen)
                    {
                        _frozenWorldPosition = _freezeAnchor.position;
                        _frozenWorldRotation = _freezeAnchor.rotation;
                        _wasFrozen = true;
                    }

                    _freezeAnchor.position = _frozenWorldPosition;
                    _freezeAnchor.rotation = _frozenWorldRotation;
                    _armature.rotation = _freezeAnchor.rotation * Quaternion.Euler(rotationOffsetEuler);
                    _armature.position = _freezeAnchor.position;

                    // 各ボーンヘルパー自身の IsActive && FreezeToWorld に従って個別固定する
                    // （APL ポーズ再生中は Anchor のみ固定し、ボーンはポーズ切り替えへ追従させる）
                    for (int i = 0; i < _boneEntries.Count; i++)
                    {
                        var entry = _boneEntries[i];
                        if (entry.Target == null || entry.Constraint == null) continue;

                        bool boneFrozen = entry.Constraint.enabled &&
                                          entry.Constraint.IsActive &&
                                          entry.Constraint.FreezeToWorld;
                        if (boneFrozen)
                        {
                            if (!entry.WasFrozen)
                            {
                                if (entry.FreezePosition)
                                {
                                    entry.FrozenWorldPos = entry.Target.position;
                                }
                                entry.FrozenWorldRot = entry.Target.rotation;
                                entry.WasFrozen = true;
                            }

                            if (entry.FreezePosition)
                            {
                                entry.Target.position = entry.FrozenWorldPos;
                            }
                            entry.Target.rotation = entry.FrozenWorldRot;
                        }
                        else if (!entry.Constraint.FreezeToWorld)
                        {
                            // Anchor が固定中のまま FreezeToWorld=true & IsActive=false（FrozenPosePlay）の場合は
                            // 初期ポーズキャッシュを保持し、ラジアル 0% 復帰時に元のポーズへ戻せるようにする。
                            entry.WasFrozen = false;
                        }
                    }
                    return;
                }

                _wasFrozen = false;
                for (int i = 0; i < _boneEntries.Count; i++)
                {
                    _boneEntries[i].WasFrozen = false;
                }
                _freezeAnchor.position = _offset.position;
                _freezeAnchor.rotation = _source.rotation;
                _armature.rotation = _freezeAnchor.rotation * Quaternion.Euler(rotationOffsetEuler);
                _armature.position = _freezeAnchor.position;
                return;
            }

            _armature.rotation = _source.rotation * Quaternion.Euler(rotationOffsetEuler);
            _armature.position = _offset.position;
        }
    }
}
