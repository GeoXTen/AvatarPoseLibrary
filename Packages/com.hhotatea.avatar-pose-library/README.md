# Avatar Pose Library (APL) — GeoXTen Mod

**AvatarPoseLibrary (APL)** は、Unity 上で VRChat 向けのアバター用ポーズを管理・適用するためのツールです。アバターのポーズを効率的に制御し、VRChat アバターの制作やカスタマイズを支援します。

> **Original Author:** このパッケージは [HhotateA / ほたてねこまじん](https://github.com/HhotateA/AvatarPoseLibrary) 氏が開発した **AvatarPoseLibrary** をベースにしたフォーク（GeoXTen Mod / `v1.2.20261206`）です。オリジナルの開発支援は [BOOTH Donation](https://hhotatea.booth.pm/items/6902222) をご利用ください。

---

## Trackings (v1.2.20270102)

Trackings メニューと FX Animator を有効にすると、最初のポーズの設定を引き継ぎます。頭・腕・指・足・移動・表情の設定は、ポーズやカテゴリを切り替えても保持されます。ポーズを解除すると体の制御が戻ります。**APL Reset** を押すと、次に選んだポーズの初期設定が適用されます。

With the Trackings menu and FX Animator enabled, the first pose supplies the initial settings. Head, Arm, Finger, Foot, Locomotion and Face selections carry over across poses, categories and variation sliders, even with all six toggles off. Stopping a pose releases control while keeping the selections for this avatar session. **APL Reset** clears them so the next pose uses its own defaults. No extra synced parameters are required.

## 📦 導入方法 / Installation

### 1. VCC / ALCOM 経由での導入（推奨 / Recommended）

専用の VPM リポジトリから **VRChat Creator Companion (VCC)** または **ALCOM** に追加すると、依存パッケージ（VRChat SDK / NDMF / Modular Avatar）を含めて自動で管理できます。

- **ワンクリック追加リンク (VCC / ALCOM):** [**Add to VCC / ALCOM（ワンクリック追加）**](https://geoxten.github.io/AvatarPoseLibrary/add.html)
- **VPM 追加ページ (Webpage):** [https://geoxten.github.io/AvatarPoseLibrary/](https://geoxten.github.io/AvatarPoseLibrary/)
- **VPM リポジトリ JSON URL:** [`https://geoxten.github.io/AvatarPoseLibrary/index.json`](https://geoxten.github.io/AvatarPoseLibrary/index.json)

#### 手順
1. [VPM ページ](https://geoxten.github.io/AvatarPoseLibrary/) を開いて **Add to VCC / ALCOM** をクリックする（または VCC / ALCOM の `Settings > Packages > Add Repository` に `https://geoxten.github.io/AvatarPoseLibrary/index.json` を追加）
2. `Selected Repos` で **Avatar Pose Library (GeoXTen Mod)** が有効になっていることを確認する
3. 対象のアバタープロジェクトを開き、**AvatarPoseLibrary (GeoXTen Mod) (`1.2.20261206`)** を追加・更新する

> **パッケージ ID・バージョンについて:** パッケージ ID は上流と同一（`com.hhotatea.avatar-pose-library`）、表示名は **`AvatarPoseLibrary (GeoXTen Mod)`**、バージョンは日付形式の安定版 **`1.2.20261206`** として配布されます。既存シーン・プレハブを維持したまま上流 `1.2.44` や旧版からスムーズに更新できます。

### 2. VPM CLI 経由での導入

```bash
vpm add repo https://geoxten.github.io/AvatarPoseLibrary/index.json
```

### 3. UnityPackage 経由での導入

1. あらかじめ以下の依存パッケージをプロジェクトに追加しておく
   ```json
   "com.vrchat.avatars": "3.8.0",
   "nadena.dev.ndmf": "1.7.9",
   "nadena.dev.modular-avatar": "1.12.5"
   ```
2. 下記 URL から最新の `.unitypackage` を取得  
   [https://github.com/GeoXTen/AvatarPoseLibrary/releases/latest/](https://github.com/GeoXTen/AvatarPoseLibrary/releases/latest/)
3. 任意の Unity プロジェクトを開き、UnityPackage をドラッグ＆ドロップ
4. 追加ファイルを確認し、**Import** をクリック

---

## 🛠️ GeoXTen Mod での追加・改善点 (`v1.2.20261206`)

上流の `1.2.44` に対して、以下の機能追加・修正を行っています。

- **Avatar Freeze / Decoy Clone（アバター固定）**
  - Expression Menu の **Settings** に **`Avatar Freeze`** トグル（カスタムアイコン `avatarFreeze.png`、5言語対応、`1 bit` 同期 Bool、Inspector の **Enable Avatar Freeze** でオン／オフ可能）を追加。
  - ネイティブ `VRCConstraint`（最大52ボーン `FreezeToWorld` スナップショット＋両手30指）と 5 ステート制御により、立ち・しゃがみ・伏せ・指ポーズ・VR／FBT の生ポーズを 1:1 固定したまま透明状態で自由に移動できます。
  - **PhysBone 完全固定（ポスト AAO・追加 0 bit）:** 固定中は全 `VRCPhysBone`（髪・服・スカート・耳・尻尾等）を空中の揺れポーズのまま静止させ、解除時に元の設定へ自動復帰します。
  - **途中参加プレイヤー座標同期（任意・`Freeze Late-Join Sync`、+12 synced bits）:** すでに固定中のインスタンスへ後から参加したプレイヤーにも固定座標と向きを自動同期します。
  - **固定中のポーズ切替＆ラジアル 0% 復帰:** 固定したまま APL ポーズを切り替えられ、ラジアル `0%`（または解除）で最初に固定した瞬間のポーズへ正確に復帰します。
- **Rotation アイコン刷新（`Rotation` / `Tilt X` / `Tilt Y` / `Tilt Z`）**
  - 4種類の回転アイコンすべてを APL 統一の太線スタイル（`2048x2048`）へ刷新。
- **ちらつきのないスムーズなポーズ遷移 (Zero-Flick Pose Transitions)**
  - `poseTransitionDuration`（既定 `0.35s`）を Inspector から調整可能。
  - `AnimPoseMotion` と `AnimPoseFx` で `AnyState -> Pose` の直接クロスフェードを構築し、`AnimPoseParam` をゼロドロップ経路（`Pose -> Default -> Reserve`）に変更することでポーズ切り替え時の瞬間的な戻りを解消。
- **カテゴリごとの Variation Slider 設定 (Per-Category Variation Slider)**
  - `PoseCategory.useVariationSlider` を追加し、カテゴリ単位でサブフォルダ内を **Radial Slider (✔)** または **Toggle ボタン一覧 (X)** から選択可能（追加同期パラメーター **0 bit**）。
- **体の回転リグ (Body Rotation Rig — Pose Hips Pivot)**
  - ポーズ適用時のみ有効な X / Y / Z 傾きラジアルパペットと `Reset Rotation` を追加。
- **コンストレイント駆動の身長・高さ調整リグ (Constraint Height Rig)**
  - VRChat の Humanoid Locomotion 環境でポーズの高さ調整が安定動作するよう修正。
- **Inspector の折りたたみ状態を維持＆既定折りたたみ (Inspector Foldout Persistence)**
  - コンポーネント選択時は全カテゴリを折りたたんだ状態で開始し、追加・削除・並び替え時も折りたたみ状態を保持。
- **上流テレメトリ・バージョン確認の無効化**
  - 新規プロジェクト導入時の `Version check failed: Request timeout` 警告や同意ダイアログを抑止。

---

## ✨ APL 基本機能 (Original Features by HhotateA)

- **パラメーター数を最小限に最適化**
  複数のメニューを統合し、制御する Int パラメーターを最小限にします。
- **サムネイル撮影機能**
  アニメーションごとに自動でサムネイルを撮影し、メニュー画像を差し替え可能。
- **トラッキング抑制**
  アニメーションごとに異なるトラッキング設定が可能。指だけを動かしたり、操作を完全に無効化することもできます。
- **コンポーネントで設定完了**
  設定はコンポーネントベース。プレハブ化可能で再利用性も高いです。
- **より人間らしい動きに**
  動きのないポーズを、自動で動画撮影に最適化された自然な動きに変換します。
- **許諾なしで再配布OK**
  アニメーションやポーズデータの配布に、商用・非商用問わず許諾なしで使うことができます。

---

## 💰 原作開発支援のお願い (Support Original Author)

APL は、完全無料・無償利用 OK のツールとして [HhotateA (ほたてねこまじん)](https://github.com/HhotateA/AvatarPoseLibrary) 氏により公開されています。商用・非商用問わず再配布も可能で、アニメーション販売やアバター改変で自由にご活用いただけます。

- **Donation (BOOTH):** https://hhotatea.booth.pm/items/6902222
- **公式マニュアル (Wiki):** https://github.com/HhotateA/AvatarPoseLibrary/wiki
- **公式 Discord:** https://discord.gg/j393GwU4Es

---

## 📄 ライセンス

このプロジェクトは **MIT ライセンス** の下で提供されます。ライセンスファイルは [LICENCE](https://github.com/GeoXTen/AvatarPoseLibrary/blob/main/Packages/com.hhotatea.avatar-pose-library/LICENCE) を参照してください。

---

## 👯 原作・共同製作メンバー (Original Credits)

- **Original Author:** ほたてねこまじん / HhotateA — https://x.com/HhotateA_xR / https://github.com/HhotateA/AvatarPoseLibrary
- **ロゴ作成:** lowteq — https://x.com/lowteq_neko
- **ストア作成:** meron-farm — https://meronfarm.booth.pm/
- **Fork & VPM Listing:** GeoXTen — https://github.com/GeoXTen/AvatarPoseLibrary
