# Avatar Pose Library (APL) — GeoXTen Mod

**AvatarPoseLibrary (APL)** は、Unity 上で VRChat 向けのアバター用ポーズを管理・適用するためのツールです。アバターのポーズを効率的に制御し、VRChat アバターの制作やカスタマイズを支援します。

> **Original Author:** このリポジトリは [HhotateA / ほたてねこまじん](https://github.com/HhotateA/AvatarPoseLibrary) 氏が開発した **AvatarPoseLibrary** をベースにしたフォーク（GeoXTen Mod / `v1.2.20261206`）です。オリジナルの開発支援は [BOOTH Donation](https://hhotatea.booth.pm/items/6902222) をご利用ください。

---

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
  - ネイティブ `VRCConstraint`（`AnimPoseFreezeAnchor` ＋ 全身主要ボーン＋両手30指ボーンの最大52ボーン `FreezeToWorld` スナップショット）と 5 ステート制御（`CaptureFreeze` / `Frozen` / `FrozenPosePlay` / `ResetCache`）により、**立ち・しゃがみ（Crouch）・伏せ（Prone）・指ポーズ・VR／FBT の生ポーズをそのまま 1:1 で完全固定したまま、プレイヤー自身は透明状態でマップ内を制限なく自由に移動**できます（PC / Quest・複数地点での再固定・Crouch／Prone 視点同期・体の回転・高さ・APL ポーズ対応）。
  - **PhysBone 完全固定（ポスト AAO・追加 0 bit）:** 固定中は Modular Avatar／AAO 最適化後の全 `VRCPhysBone`（髪・スカート・服・耳・尻尾・揺れ物）を `resetWhenDisabled = false` で安全に停止し、**T ポーズへ戻さず空中の揺れポーズそのまま 1:1 静止**（重力・風・コライダー干渉・他プレイヤーのグラブ無効、既存 FX 衣装トグルおよび同一 GameObject 内複数 PhysBone にも対応）。解除時は元の設定へ自動復帰します。
  - **途中参加プレイヤー座標同期（任意・`Freeze Late-Join Sync`、+12 synced bits）:** Inspector の **Freeze Late-Join Sync** を有効にすると、すでに固定中のワールドへ途中参加（Late Join）してきたプレイヤーにも、`±512m` 範囲・約 `1cm` / `<0.25°` 精度で固定地点と向きを自動同期します（同期完了後は Contact を自動停止して CPU 負荷ゼロ）。
  - **固定中のポーズ切替＆ラジアル 0% で初期ポーズ復帰:** 固定したまま離れた場所から APL ポーズ・バリエーションラジアル・ミラー・速度を自由に切り替えられ、ラジアルを `0%` に戻す（またはポーズ解除する）と最初に固定した瞬間のポーズへ正確に復帰します。
  - Modular Avatar 統合衣装を含む全 `SkinnedMeshRenderer` のバウンズ／`probeAnchor`／`AlwaysAnimate` 保護により、遠距離やカメラ外へ移動してもカリング・暗転や解除遅延が発生しません。
- **Rotation アイコン刷新（`Rotation` / `Tilt X` / `Tilt Y` / `Tilt Z`）**
  - 4種類の回転アイコンすべてを APL 統一の太線スタイル（`2048x2048`、`#FFFFFF`＋`#4F4C4C` 輪郭、立体 3D 軌道アーク、右上の大きな `X`/`Y`/`Z`）に刷新しました。
- **ちらつきのないスムーズなポーズ遷移 (Zero-Flick Pose Transitions)**
  - `poseTransitionDuration`（既定 `0.35s`）を Inspector から調整可能。
  - `AnimPoseMotion` と `AnimPoseFx` で `AnyState -> Pose` の直接クロスフェードを構築し、`AnimPoseParam` をゼロドロップ経路（`Pose -> Default -> Reserve`）に変更することでポーズ切り替え時の瞬間的な戻りを解消。
- **カテゴリごとの Variation Slider 設定 (Per-Category Variation Slider)**
  - `PoseCategory.useVariationSlider` を追加し、カテゴリ単位でサブフォルダ内を **Radial Slider (✔)** または **Toggle ボタン一覧 (X)** から選択可能。
  - カテゴリ別の Float / Int はすべて `localOnly = true` とし、単一の同期パラメーター `AnimPoseFlag` に統合しているため **追加の同期パラメーター消費は 0 bit**。
- **体の回転リグ (Body Rotation Rig — Pose Hips Pivot)**
  - ポーズ適用時のみ有効な X / Y / Z 傾きラジアルパペットと `Reset Rotation` を追加。各ポーズの Hips 位置を基準としたコンストレイント駆動リグにより、クリップを編集せず傾斜面へ合わせられます。
- **コンストレイント駆動の身長・高さ調整リグ (Constraint Height Rig)**
  - VRChat の Humanoid Locomotion 環境でポーズの高さ調整が安定動作するよう修正。
- **Inspector の折りたたみ状態を維持＆既定折りたたみ (Inspector Foldout Persistence)**
  - コンポーネント選択時は全カテゴリの `Pose List` を折りたたんだ状態から開始し、ポーズやカテゴリの追加・削除・並び替え時に展開状態がリセットされないよう修正。
- **上流テレメトリ・バージョン確認の無効化**
  - `Resources/TelemetryConfiguration.asset` および C# 側で上流 Google Apps Script への自動バージョン確認・テレメトリ送信を無効化し、新規プロジェクト導入時の `Version check failed: Request timeout` 警告や同意ダイアログを抑止しました。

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

## 🤝 PRの作成方法

1. リポジトリ右上の「Fork」ボタンをクリックし、自分のアカウントにコピーします。
2. ブランチを作成します。
   ```bash
   git checkout -b feature/your-feature-name
   ```
3. 必要な修正や追加を行い、コミットします。
   ```bash
   git add .
   git commit -m "Add: 追加したアセットの概要"
   # または "Feature: ..." / "Fix: ..."
   ```
4. ブランチをリモートにプッシュします。
   ```bash
   git push origin feature/your-feature-name
   ```
5. GitHub 上で Pull Request を作成してください。

※ バージョンコードの更新はメンテナーが行います。

---

## 💰 原作開発支援のお願い (Support Original Author)

APL は、完全無料・無償利用 OK のツールとして [HhotateA (ほたてねこまじん)](https://github.com/HhotateA/AvatarPoseLibrary) 氏により公開されています。商用・非商用問わず再配布も可能で、アニメーション販売やアバター改変で自由にご活用いただけます。

もし APL を利用したコンテンツ（アバター、衣装、ポーズ集など）で一定以上の収益や反響があった場合は、原作者の活動継続のために投げ銭・宣伝などでご支援いただけると嬉しいです。

- **Donation (BOOTH):** https://hhotatea.booth.pm/items/6902222
- **公式マニュアル (Wiki):** https://github.com/HhotateA/AvatarPoseLibrary/wiki
- **公式 Discord:** https://discord.gg/j393GwU4Es

---

## 📄 ライセンス

このプロジェクトは **MIT ライセンス** の下で提供されます。

- 商用・非商用問わず利用することが可能です。
- 再配布する場合も、許諾は必要ありません。

ライセンスファイルは [LICENCE](https://github.com/GeoXTen/AvatarPoseLibrary/blob/main/Packages/com.hhotatea.avatar-pose-library/LICENCE) を参照してください。

---

## 👯 原作・共同製作メンバー (Original Credits)

- **Original Author:** ほたてねこまじん / HhotateA — https://x.com/HhotateA_xR / https://github.com/HhotateA/AvatarPoseLibrary
- **ロゴ作成:** lowteq — https://x.com/lowteq_neko
- **ストア作成:** meron-farm — https://meronfarm.booth.pm/
- **Fork & VPM Listing:** GeoXTen — https://github.com/GeoXTen/AvatarPoseLibrary

---

## 🔒 プライバシーと利用状況データ

APL が送信する利用状況データ、エラーレポート、送信先、設定変更方法については、[プライバシーポリシー](https://geoxten.github.io/AvatarPoseLibrary/privacy.html) を参照してください。
