export type Lang = 'en' | 'ja';

export const LINKS = {
  listingUrl: 'https://geoxten.github.io/AvatarPoseLibrary/index.json',
  vccAddUrl:
    'vcc://vpm/addRepo?url=https://geoxten.github.io/AvatarPoseLibrary/index.json',
  vpmCliCmd:
    'vpm add repo https://geoxten.github.io/AvatarPoseLibrary/index.json',
  githubRepo: 'https://github.com/GeoXTen/AvatarPoseLibrary',
  githubLatestRelease: 'https://github.com/GeoXTen/AvatarPoseLibrary/releases/latest/',
  githubLatestApi:
    'https://api.github.com/repos/GeoXTen/AvatarPoseLibrary/releases/latest',
  upstreamRepo: 'https://github.com/HhotateA/AvatarPoseLibrary',
  upstreamSite: 'https://www.hhotatea.com/',
  wikiUrl: 'https://github.com/HhotateA/AvatarPoseLibrary/wiki',
  discordUrl: 'https://discord.gg/j393GwU4Es',
  boothDonationUrl: 'https://hhotatea.booth.pm/items/6902222',
  boothFormUrl: 'https://forms.gle/L543ePjPLmEt4gBz7',
  boothGasEndpoint:
    'https://script.google.com/macros/s/AKfycbzexlBYViKpPiYe56DxKL9t1dkZ1L3-manto_9RXOueMdH78Kh0cSJQmyqDfSsf_Ek9/exec',
  lowteqUrl: 'https://x.com/lowteq_neko',
  meronFarmUrl: 'https://meronfarm.booth.pm/',
  hhotateaXUrl: 'https://x.com/HhotateA_xR',
  licenseUrl:
    'https://github.com/GeoXTen/AvatarPoseLibrary/blob/main/Packages/com.hhotatea.avatar-pose-library/LICENCE',
  privacyUrl: './privacy.html',
} as const;

export interface ModChangeItem {
  id: string;
  index: string;
  title: string;
  summary: string;
  detail: string;
  scope: string;
}

export interface CoreCapability {
  title: string;
  description: string;
}

export interface SiteCopy {
  nav: {
    install: string;
    changes: string;
    gallery: string;
    github: string;
    menuOpen: string;
    menuClose: string;
  };
  hero: {
    title: string;
    forkNote: string;
    description: string;
    addToVcc: string;
    downloadUnityPkg: string;
    manual: string;
    discordLabel: string;
    boothLabel: string;
    vpmUrlLabel: string;
    copyUrl: string;
    copied: string;
    releaseLoading: string;
    releaseFallback: string;
  };
  install: {
    heading: string;
    lead: string;
    tabs: {
      vcc: string;
      unitypackage: string;
      cli: string;
    };
    vccSteps: { title: string; body: string }[];
    vccNote: string;
    pkgSteps: { title: string; body: string }[];
    pkgDepsLabel: string;
    cliIntro: string;
    cliFollowup: string;
    copyCmd: string;
  };
  manifest: {
    heading: string;
    loading: string;
    errorTitle: string;
    errorBody: string;
    retry: string;
    empty: string;
    packageId: string;
    version: string;
    listingId: string;
    author: string;
    dependencies: string;
    technicalDetails: string;
    shaLabel: string;
    copySha: string;
    directZip: string;
    rawJson: string;
  };
  modSection: {
    heading: string;
    lead: string;
    scopeLabel: string;
    items: ModChangeItem[];
  };
  coreSection: {
    heading: string;
    lead: string;
    items: CoreCapability[];
  };
  gallery: {
    heading: string;
    lead: string;
    pause: string;
    play: string;
    registerForm: string;
    loading: string;
    error: string;
    retry: string;
    fallbackNote: string;
  };
  footer: {
    originalBy: string;
    originalName: string;
    coCreatorsPrefix: string;
    logoBy: string;
    storeBy: string;
    forkBy: string;
    license: string;
    privacy: string;
    upstreamRepo: string;
  };
}

export const COPY: Record<Lang, SiteCopy> = {
  en: {
    nav: {
      install: 'Install',
      changes: 'Mod Changes',
      gallery: 'BOOTH Gallery',
      github: 'GitHub',
      menuOpen: 'Open navigation menu',
      menuClose: 'Close navigation menu',
    },
    hero: {
      title: 'Avatar Pose Library',
      forkNote: 'GeoXTen Mod VPM Listing (Original by HhotateA)',
      description:
        'Manage and apply VRChat avatar poses in Unity with minimal synced parameters, automatic thumbnails, and modular components. This VPM repository distributes the GeoXTen fork for VCC and ALCOM.',
      addToVcc: 'Add to VCC / ALCOM',
      downloadUnityPkg: 'Download UnityPackage',
      manual: 'Manual (Wiki)',
      discordLabel: 'Original APL Discord',
      boothLabel: 'Support HhotateA on BOOTH',
      vpmUrlLabel: 'VPM Repository URL',
      copyUrl: 'Copy URL',
      copied: 'Copied',
      releaseLoading: 'Checking latest release...',
      releaseFallback: 'Open GitHub Releases',
    },
    install: {
      heading: 'Installation',
      lead: 'Add this VPM listing to VRChat Creator Companion or ALCOM so dependencies resolve automatically, or import the standalone UnityPackage.',
      tabs: {
        vcc: 'VCC / ALCOM',
        unitypackage: 'UnityPackage',
        cli: 'VPM CLI',
      },
      vccSteps: [
        {
          title: 'Register the repository',
          body: 'Click "Add to VCC / ALCOM" above, or open Settings > Packages > Add Repository in VCC/ALCOM and paste the index.json URL.',
        },
        {
          title: 'Confirm the listing is enabled',
          body: 'Make sure "Avatar Pose Library (GeoXTen Mod)" is checked in your Selected Repos list.',
        },
        {
          title: 'Install v1.2.20261206 into your project',
          body: 'Open your Avatar project in VCC or ALCOM and add AvatarPoseLibrary (GeoXTen Mod). Required versions of VRChat SDK, NDMF, and Modular Avatar resolve automatically.',
        },
      ],
      vccNote:
        'Package ID stays com.hhotatea.avatar-pose-library (version 1.2.20261206, displayName "AvatarPoseLibrary (GeoXTen Mod)"), so it updates cleanly over upstream 1.2.44 without breaking existing avatar scenes.',
      pkgSteps: [
        {
          title: 'Install required dependencies first',
          body: 'Ensure your Unity project already includes the minimum VRChat SDK, NDMF, and Modular Avatar packages listed below.',
        },
        {
          title: 'Download the latest release package',
          body: 'Click "Download UnityPackage" in the hero section or grab it from GeoXTen/AvatarPoseLibrary Releases.',
        },
        {
          title: 'Import into Unity',
          body: 'Drag and drop the .unitypackage into your Unity project window, review the asset list, and click Import.',
        },
      ],
      pkgDepsLabel: 'Required dependencies',
      cliIntro:
        'If you manage VRChat packages from the command line with vrc-get or the official VPM CLI, add the repository with:',
      cliFollowup:
        'Then install com.hhotatea.avatar-pose-library into your avatar project directory.',
      copyCmd: 'Copy command',
    },
    manifest: {
      heading: 'Live VPM Manifest',
      loading: 'Loading repository metadata from index.json...',
      errorTitle: 'Could not read index.json',
      errorBody:
        'Check your connection or open the raw manifest URL directly. You can still register the URL in VCC or ALCOM.',
      retry: 'Retry',
      empty: 'No packages are currently listed in this repository manifest.',
      packageId: 'Package ID',
      version: 'Latest Version',
      listingId: 'Listing ID',
      author: 'Maintainer',
      dependencies: 'VPM Dependencies',
      technicalDetails: 'SHA-256 & archive links',
      shaLabel: 'Archive SHA-256',
      copySha: 'Copy SHA-256',
      directZip: 'Download VPM .zip',
      rawJson: 'Inspect raw index.json',
    },
    modSection: {
      heading: 'GeoXTen Mod Additions',
      lead: 'Changes built on top of HhotateA upstream 1.2.44 and shipped in 1.2.20261206. Select any item to inspect implementation details.',
      scopeLabel: 'Affected scope',
      items: [
        {
          id: 'avatar-freeze',
          index: '01',
          title: 'Avatar Freeze / Decoy Clone (52-Bone + PhysBone Freeze)',
          summary:
            'Freeze your exact live standing, crouch, prone, finger, VR/FBT, and mid-air PhysBone pose in place (1 synced bit) while freely walking around invisibly, with pose switching and radial-0% initial-pose restore.',
          detail:
            'Adds a Settings -> Avatar Freeze toggle backed by AnimPoseFreezeAnchor + up to 52 native VRCConstraint bone helpers (body + 30 fingers) in a 5-state machine (CaptureFreeze / Frozen / FrozenPosePlay / ResetCache), post-AAO VRCPhysBone freeze (+0 bits, preserving mid-air sway via resetWhenDisabled = false), SkinnedMeshRenderer bounds/probeAnchor/AlwaysAnimate protection, and optional 12-bit Freeze Late-Join Sync (±512m, ~1cm / <0.25° precision).',
          scope: 'BodyRotationRigBuilder, FreezePhysBoneBuilder, FreezeLateJoinSyncBuilder, AnimationLayerBuilder',
        },
        {
          id: 'smooth-transition',
          index: '02',
          title: 'Zero-flick pose transitions',
          summary:
            'Configurable cross-fade duration (default 0.35s) with direct AnyState to Pose transitions so switching poses no longer snaps through rest pose.',
          detail:
            'Replaces the intermediate reset hop with direct AnyState -> Pose transitions in both AnimPoseMotion and AnimPoseFx, paired with zero-drop AnimPoseParam routing (Pose -> Default -> Reserve) and a per-library poseTransitionDuration slider in the Inspector.',
          scope: 'AnimationLayerBuilder, AnimatorBuilder, Inspector',
        },
        {
          id: 'per-category-slider',
          index: '03',
          title: 'Per-category Variation Slider',
          summary:
            'Choose radial slider or toggle buttons independently for each pose category subfolder with zero extra synced VRChat parameter bits.',
          detail:
            'Adds PoseCategory.useVariationSlider. Checked categories expose a Radial Puppet inside their subfolder, while unchecked categories keep standard toggle buttons. All per-category variation floats and toggle ints stay localOnly = true and funnel through the single synced AnimPoseFlag.',
          scope: 'MenuBuilder, ParameterBuilder, AnimatorBuilder',
        },
        {
          id: 'body-rotation',
          index: '04',
          title: 'Body Rotation Rig & Redesigned Icons',
          summary:
            'Pose-gated X, Y, and Z tilt radial puppets anchored to each pose Hips pivot, plus unified 2048px APL-style Rotation and Avatar Freeze menu icons.',
          detail:
            'Uses a constraint-driven rotation rig anchored to each pose Hips position rather than generic Armature transform curves, paired with redesigned high-contrast Rotation / Tilt X / Y / Z and Avatar Freeze icons clear of VRChat radial badges.',
          scope: 'BodyRotationRigBuilder, MenuBuilder, Resources',
        },
        {
          id: 'height-rig',
          index: '05',
          title: 'Constraint-driven Height Rig',
          summary:
            'Reliable vertical pose offset inside VRChat Humanoid locomotion.',
          detail:
            'Aligns height adjustment with the same constraint rig pipeline so height offsets remain stable alongside custom poses, body rotation, and Avatar Freeze.',
          scope: 'BodyRotationRigBuilder, AnimationLayerBuilder',
        },
        {
          id: 'inspector-foldouts',
          index: '06',
          title: 'Inspector foldout defaults, persistence & clean import',
          summary:
            'Pose categories start neatly collapsed, preserve foldout state across edits, and upstream version-check/telemetry timeouts are disabled.',
          detail:
            'Starts category Pose Lists collapsed by default, preserves _categoryKeys and _poseKeys across SerializedObject updates, guards _poseLists indexing, and disables upstream Google Apps Script version-check/telemetry requests so fresh imports produce zero timeout warnings.',
          scope: 'AvatarPoseLibraryEditor, TelemetryConfiguration, TelemetrySupport',
        },
      ],
    },
    coreSection: {
      heading: 'Core APL Capabilities (Original by HhotateA)',
      lead: 'All upstream Avatar Pose Library features remain intact and compatible with existing pose prefabs.',
      items: [
        {
          title: 'Minimal synced parameters',
          description:
            'Combines multiple pose menus into a compact integer parameter budget to preserve VRChat avatar memory.',
        },
        {
          title: 'Automatic pose thumbnails',
          description:
            'Captures preview thumbnails per animation clip and assigns them to each avatar expression menu automatically.',
        },
        {
          title: 'Per-pose tracking control',
          description:
            'Configure tracking locks per clip, from leaving only fingers active to disabling full-body input.',
        },
        {
          title: 'Component & prefab workflow',
          description:
            'All configuration lives on components so pose setups stay non-destructive, reusable, and easy to prefab.',
        },
        {
          title: 'Natural motion conversion',
          description:
            'Converts static single-frame poses into subtle, natural motion suited for VRChat photography and video.',
        },
        {
          title: 'MIT license & free redistribution',
          description:
            'Redistribute compatible animations and pose data for commercial or non-commercial projects without permission.',
        },
      ],
    },
    gallery: {
      heading: 'APL-Compatible BOOTH Items',
      lead: 'Community pose packs and items registered on HhotateA official APL catalog.',
      pause: 'Pause scroll',
      play: 'Resume scroll',
      registerForm: 'Register an APL-compatible item (BOOTH form)',
      loading: 'Loading BOOTH catalog...',
      error: 'Unable to load the BOOTH item feed right now. Check your network and try again.',
      retry: 'Retry',
      fallbackNote: 'Showing cached catalog snapshot because the live BOOTH feed did not respond.',
    },
    footer: {
      originalBy: 'Original AvatarPoseLibrary created by',
      originalName: 'HhotateA (ほたてねこまじん)',
      coCreatorsPrefix: 'Co-creators:',
      logoBy: 'Logo by',
      storeBy: 'Store by',
      forkBy: 'Fork & VPM listing maintained by GeoXTen',
      license: 'MIT License',
      privacy: 'Privacy Policy',
      upstreamRepo: 'Original Repository',
    },
  },
  ja: {
    nav: {
      install: '導入方法',
      changes: 'フォーク変更点',
      gallery: '対応商品',
      github: 'GitHub',
      menuOpen: 'ナビゲーションメニューを開く',
      menuClose: 'ナビゲーションメニューを閉じる',
    },
    hero: {
      title: 'Avatar Pose Library',
      forkNote: 'GeoXTen Mod VPM リスト（原作：ほたてねこまじん / HhotateA）',
      description:
        'Unity 上で VRChat 向けのアバター用ポーズを管理・適用するためのツールです。この VPM リポジトリから VCC / ALCOM 経由で GeoXTen Mod 版を導入できます。',
      addToVcc: 'VCC / ALCOM に追加',
      downloadUnityPkg: 'UnityPackage をダウンロード',
      manual: 'マニュアル (Wiki)',
      discordLabel: '公式 APL Discord',
      boothLabel: 'BOOTH で原作開発を支援',
      vpmUrlLabel: 'VPM リポジトリ URL',
      copyUrl: 'URL をコピー',
      copied: 'コピーしました',
      releaseLoading: '最新リリースを確認中...',
      releaseFallback: 'GitHub Releases を開く',
    },
    install: {
      heading: '導入方法',
      lead: 'VCC / ALCOM にリポジトリを追加すると依存パッケージを含めて自動で管理できます。UnityPackage からの手動導入にも対応しています。',
      tabs: {
        vcc: 'VCC / ALCOM',
        unitypackage: 'UnityPackage',
        cli: 'VPM CLI',
      },
      vccSteps: [
        {
          title: 'リポジトリを登録する',
          body: '上の「VCC / ALCOM に追加」をクリックするか、Settings > Packages > Add Repository に index.json の URL を貼り付けて追加します。',
        },
        {
          title: 'リストの有効化を確認する',
          body: 'Selected Repos で「Avatar Pose Library (GeoXTen Mod)」にチェックが入っていることを確認します。',
        },
        {
          title: 'v1.2.20261206 をプロジェクトへ導入する',
          body: '対象のアバタープロジェクトを開き、AvatarPoseLibrary (GeoXTen Mod) を追加してください。VRChat SDK・NDMF・Modular Avatar の依存関係は自動で解決されます。',
        },
      ],
      vccNote:
        'パッケージ ID は上流と同一（com.hhotatea.avatar-pose-library）、表示名は「AvatarPoseLibrary (GeoXTen Mod)」、バージョンは 1.2.20261206（安定版・日付形式）として配布されるため、既存のシーンを維持したまま上流 1.2.44 から更新できます。',
      pkgSteps: [
        {
          title: '依存パッケージを先に導入する',
          body: 'Unity プロジェクトに下記の VRChat SDK・NDMF・Modular Avatar が入っていることを確認します。',
        },
        {
          title: '最新の UnityPackage を取得する',
          body: '上部の「UnityPackage をダウンロード」ボタン、または GeoXTen/AvatarPoseLibrary の Releases から取得します。',
        },
        {
          title: 'Unity へインポートする',
          body: 'Unity プロジェクトに .unitypackage をドラッグ＆ドロップし、内容を確認して Import をクリックします。',
        },
      ],
      pkgDepsLabel: '必要な依存パッケージ',
      cliIntro:
        'vrc-get や VPM CLI を使ってコマンドラインからリポジトリを追加する場合は、以下を実行します。',
      cliFollowup:
        '追加後、アバタープロジェクト内で com.hhotatea.avatar-pose-library をインストールしてください。',
      copyCmd: 'コマンドをコピー',
    },
    manifest: {
      heading: 'VPM マニフェスト情報',
      loading: 'index.json からパッケージ情報を読み込み中...',
      errorTitle: 'index.json の読み込みに失敗しました',
      errorBody:
        'ネットワーク状態を確認するか、下のリンクから直接確認してください。URL 自体は VCC / ALCOM へ登録できます。',
      retry: '再読み込み',
      empty: 'このマニフェストには現在パッケージが登録されていません。',
      packageId: 'パッケージ ID',
      version: '最新バージョン',
      listingId: 'リスト ID',
      author: 'メンテナンス',
      dependencies: 'VPM 依存関係',
      technicalDetails: 'SHA-256 とアーカイブリンク',
      shaLabel: 'アーカイブ SHA-256',
      copySha: 'SHA-256 をコピー',
      directZip: 'VPM .zip をダウンロード',
      rawJson: 'index.json を直接見る',
    },
    modSection: {
      heading: 'GeoXTen Mod での追加・改善点',
      lead: '上流 1.2.44 をベースに 1.2.20261206 で追加した変更点です。各項目を選択すると実装詳細を確認できます。',
      scopeLabel: '変更対象',
      items: [
        {
          id: 'avatar-freeze',
          index: '01',
          title: 'Avatar Freeze / Decoy Clone（52ボーン＋PhysBone完全固定）',
          summary:
            '立ち・しゃがみ・伏せ・指・VR/FBT・揺れ物の生ポーズを 1:1 固定したまま透明状態で自由に移動可能（基本 1 bit）。固定中のポーズ切替やラジアル 0% での初期ポーズ復帰、任意の途中参加同期にも対応。',
          detail:
            'Settings に Avatar Freeze トグルを追加。最大52ボーン（全身＋両手30指）の FreezeToWorld スナップショットと5ステート制御、ポスト AAO の全 VRCPhysBone 空中静止（+0 bit）、SkinnedMeshRenderer のカリング保護、および任意の 12-bit Freeze Late-Join Sync（±512m、約 1cm / <0.25° 精度）を実装しています。',
          scope: 'BodyRotationRigBuilder, FreezePhysBoneBuilder, FreezeLateJoinSyncBuilder, AnimationLayerBuilder',
        },
        {
          id: 'smooth-transition',
          index: '02',
          title: 'ちらつきのないスムーズなポーズ遷移',
          summary:
            '遷移時間（既定 0.35 秒）を設定可能にし、AnyState から目的のポーズへ直接クロスフェードすることで切り替え時の瞬間的な戻りを解消しました。',
          detail:
            'AnimPoseMotion / AnimPoseFx で AnyState -> Pose への直接遷移を構築し、AnimPoseParam をゼロドロップ経路（Pose -> Default -> Reserve）に変更。Inspector から poseTransitionDuration を調整できます。',
          scope: 'AnimationLayerBuilder, AnimatorBuilder, Inspector',
        },
        {
          id: 'per-category-slider',
          index: '03',
          title: 'カテゴリごとの Variation Slider 切り替え',
          summary:
            'カテゴリ単位でサブフォルダ内をラジアルスライダーにするかトグル一覧にするか選択可能。同期パラメーターの追加消費は 0 bit です。',
          detail:
            'PoseCategory.useVariationSlider を追加。オンのカテゴリはサブフォルダ内にラジアルパペット、オフのカテゴリは通常トグルを生成します。カテゴリ別の Float / Int はすべて localOnly = true とし、同期済みの AnimPoseFlag に統合しています。',
          scope: 'MenuBuilder, ParameterBuilder, AnimatorBuilder',
        },
        {
          id: 'body-rotation',
          index: '04',
          title: '体の回転リグ＆アイコン刷新',
          summary:
            '各ポーズの Hips 基準ピボットで X / Y / Z 傾き調整が可能。Rotation・Tilt X/Y/Z・Avatar Freeze の各アイコンも 2048px の APL 統一デザインに刷新しました。',
          detail:
            'Humanoid マッスル制御と競合する Armature 直接カーブを避け、コンストレイント駆動リグで Unity Play Mode と VRChat の両方で動作。VRChat ラジアル表示と重なっても視認しやすい太線アイコンを採用しています。',
          scope: 'BodyRotationRigBuilder, MenuBuilder, Resources',
        },
        {
          id: 'height-rig',
          index: '05',
          title: 'コンストレイント駆動の身長・高さ調整リグ',
          summary:
            'VRChat の Humanoid Locomotion 環境でポーズの高さ調整が安定して機能するよう修正しました。',
          detail:
            '体の回転リグと共通のコンストレイント制御に統合することで、ポーズ切り替え・回転・Avatar Freeze と併用しても高さオフセットが崩れないようにしています。',
          scope: 'BodyRotationRigBuilder, AnimationLayerBuilder',
        },
        {
          id: 'inspector-foldouts',
          index: '06',
          title: 'Inspector 既定折りたたみ・状態維持＆タイムアウト警告解消',
          summary:
            'コンポーネント選択時は全カテゴリを折りたたんだ状態で開始し、編集時も開閉状態を維持。新規導入時の上流バージョン確認タイムアウト警告も無効化しました。',
          detail:
            'Pose List の既定折りたたみと _categoryKeys / _poseKeys 保持・境界チェックに加え、TelemetryConfiguration および C# 側で上流 Google Apps Script 通信を無効化し、クリーンにインポートできます。',
          scope: 'AvatarPoseLibraryEditor, TelemetryConfiguration, TelemetrySupport',
        },
      ],
    },
    coreSection: {
      heading: 'APL 基本機能（原作：HhotateA）',
      lead: 'オリジナルの Avatar Pose Library が持つ機能と既存プレハブとの互換性をそのまま維持しています。',
      items: [
        {
          title: 'パラメーター最適化',
          description:
            '複数のメニューを自動で統合し、アバターの同期パラメーター消費量を最小限に抑えます。',
        },
        {
          title: 'サムネイル自動撮影',
          description:
            'ポーズごとに自動でサムネイルを撮影し、アバター別のメニュー画像を差し替えます。',
        },
        {
          title: '細やかなトラッキング制御',
          description:
            '指だけを動かしたり全身入力を無効化するなど、ポーズ単位でトラッキング設定を変更できます。',
        },
        {
          title: 'コンポーネントで設定完了',
          description:
            '設定はコンポーネントベースで完結し、非破壊のままプレハブ化して再利用できます。',
        },
        {
          title: 'より人間らしい動きに変換',
          description:
            '動きのないポーズを、動画や写真撮影に適した自然な動きへ自動で変換します。',
        },
        {
          title: 'MIT ライセンス・再配布 OK',
          description:
            '本ツールに対応したアニメーションやポーズデータを、商用・非商用問わず許諾なしで配布できます。',
        },
      ],
    },
    gallery: {
      heading: 'APL 対応商品（BOOTH）',
      lead: 'HhotateA 氏の公式 APL 対応商品カタログに登録されているポーズ・アイテム一覧です。',
      pause: 'スクロールを一時停止',
      play: 'スクロールを再開',
      registerForm: 'APL 対応商品登録フォーム',
      loading: 'BOOTH 対応商品を読み込み中...',
      error: '対応商品一覧の取得に失敗しました。通信状況を確認して再読み込みしてください。',
      retry: '再読み込み',
      fallbackNote: '外部フィードに接続できなかったため、ローカルのカタログ一覧を表示しています。',
    },
    footer: {
      originalBy: '原作 AvatarPoseLibrary 制作：',
      originalName: 'ほたてねこまじん (HhotateA)',
      coCreatorsPrefix: '共同製作：',
      logoBy: 'ロゴ',
      storeBy: 'ストア',
      forkBy: 'フォーク・VPM リスト管理：GeoXTen',
      license: 'MIT ライセンス',
      privacy: 'プライバシーポリシー',
      upstreamRepo: 'オリジナルリポジトリ',
    },
  },
};
