# Avatar Pose Library (APL) — GeoXTen Mod

**AvatarPoseLibrary (APL)** は、Unity 上で VRChat 向けのアバター用ポーズを管理・適用するためのツールです。アバターのポーズを効率的に制御し、VRChat アバターの制作やカスタマイズを支援します。

> **Original Author:** このリポジトリは [HhotateA / ほたてねこまじん](https://github.com/HhotateA/AvatarPoseLibrary) 氏が開発した **AvatarPoseLibrary** をベースにしたフォーク（GeoXTen Mod / `v1.2.45-20261130`）です。オリジナルの開発支援は [BOOTH Donation](https://hhotatea.booth.pm/items/6902222) をご利用ください。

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
3. 対象のアバタープロジェクトを開き、パッケージフィルターで **Show Prereleases**（プレリリースを表示）を有効にして **AvatarPoseLibrary (GeoXTen Mod) (`1.2.45-20261130`)** を追加・更新する

> **パッケージ ID・バージョンについて:** パッケージ ID は上流と同一（`com.hhotatea.avatar-pose-library`）、表示名は **`AvatarPoseLibrary (GeoXTen Mod)`**、バージョンは日付タグ付きの **`1.2.45-20261130`** として配布されます。SemVer 仕様上 `-20261130` はプレリリース扱いとなるため、VCC / ALCOM で **Show Prereleases** をオンにして選択してください。既存シーン・プレハブを維持したまま上流 `1.2.44` から更新できます。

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

## 🛠️ GeoXTen Mod での追加・改善点 (`v1.2.45`)

上流の `1.2.44` に対して、以下の機能追加・修正を行っています。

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
- **Inspector の折りたたみ状態を維持 (Inspector Foldout Persistence)**
  - ポーズやカテゴリの追加・削除・並び替え時に、全カテゴリが一斉に展開されてしまう不具合および `_poseLists` 境界外挿入エラーを修正。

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
