export type Lang = 'en' | 'ja';

export const LINKS = {
  listingUrl: 'https://geoxten.github.io/AvatarPoseLibrary/index.json',
  vccAddUrl:
    'vcc://vpm/addRepo?url=https://geoxten.github.io/AvatarPoseLibrary/index.json',
  vpmCliCmd:
    'vpm add repo https://geoxten.github.io/AvatarPoseLibrary/index.json',
  githubRepo: 'https://github.com/GeoXTen/AvatarPoseLibrary',
  githubLatestRelease:
    'https://github.com/GeoXTen/AvatarPoseLibrary/releases/latest/',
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

export interface FreezeSpecRow {
  feature: string;
  cost: string;
  behavior: string;
}

export interface MenuIconPreview {
  src: string;
  label: string;
  note: string;
}

export interface ModChangeItem {
  id: string;
  title: string;
  costTag: string;
  summary: string;
  detail: string;
  files: string;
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
    themeToDark: string;
    themeToLight: string;
  };
  hero: {
    eyebrow: string;
    headline: string;
    description: string;
    addToVcc: string;
    downloadUnityPkg: string;
    manual: string;
    discordLabel: string;
    boothLabel: string;
    vpmUrlLabel: string;
    copyUrl: string;
    copied: string;
    releaseFallback: string;
  };
  manifest: {
    heading: string;
    loading: string;
    errorTitle: string;
    errorBody: string;
    retry: string;
    empty: string;
    packageId: string;
    displayName: string;
    version: string;
    unityTarget: string;
    author: string;
    dependencies: string;
    technicalDetails: string;
    shaLabel: string;
    copySha: string;
    directZip: string;
    rawJson: string;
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
  freezeSection: {
    heading: string;
    lead: string;
    tableHeaders: {
      feature: string;
      cost: string;
      behavior: string;
    };
    rows: FreezeSpecRow[];
    menuHeading: string;
    menuNote: string;
    icons: MenuIconPreview[];
  };
  modSection: {
    heading: string;
    lead: string;
    filesLabel: string;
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
    coCreatorsLabel: string;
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
      changes: 'Changes',
      gallery: 'BOOTH items',
      github: 'GitHub',
      menuOpen: 'Open navigation menu',
      menuClose: 'Close navigation menu',
      themeToDark: 'Switch to dark theme',
      themeToLight: 'Switch to light theme',
    },
    hero: {
      eyebrow: 'GeoXTen Mod for HhotateA Avatar Pose Library',
      headline: 'VRChat pose tool with live bone and PhysBone freeze.',
      description:
        'This VPM repository distributes GeoXTen Mod, a fork of Avatar Pose Library by HhotateA. It adds world-space avatar freeze, post-AAO PhysBone locking, smooth pose cross-fades, and per-category variation sliders.',
      addToVcc: 'Add to VCC or ALCOM',
      downloadUnityPkg: 'Download UnityPackage',
      manual: 'Wiki manual',
      discordLabel: 'HhotateA Discord',
      boothLabel: 'Support HhotateA on BOOTH',
      vpmUrlLabel: 'VPM repository URL',
      copyUrl: 'Copy URL',
      copied: 'Copied',
      releaseFallback: 'Open GitHub releases',
    },
    manifest: {
      heading: 'Package manifest',
      loading: 'Loading metadata from index.json...',
      errorTitle: 'Could not load index.json',
      errorBody:
        'Check your connection or open the manifest link directly. You can still paste the VPM repository URL into VCC or ALCOM.',
      retry: 'Retry',
      empty: 'No packages appear in index.json right now.',
      packageId: 'Package ID',
      displayName: 'Display name',
      version: 'Version',
      unityTarget: 'Unity version',
      author: 'Author',
      dependencies: 'Required packages',
      technicalDetails: 'Archive SHA-256 and direct links',
      shaLabel: 'Zip SHA-256',
      copySha: 'Copy SHA-256',
      directZip: 'Download VPM zip',
      rawJson: 'Open index.json',
    },
    install: {
      heading: 'Install',
      lead: 'Use VCC or ALCOM so VRChat SDK, NDMF, and Modular Avatar install automatically. You can also import the standalone UnityPackage.',
      tabs: {
        vcc: 'VCC or ALCOM',
        unitypackage: 'UnityPackage',
        cli: 'VPM CLI',
      },
      vccSteps: [
        {
          title: 'Add the VPM repository',
          body: 'Click "Add to VCC or ALCOM" above. You can also open Settings, then Packages, then Add Repository and paste the index.json URL.',
        },
        {
          title: 'Enable the repository in your project',
          body: 'Open Selected Repos and verify that "Avatar Pose Library (GeoXTen Mod)" is checked.',
        },
        {
          title: 'Install version 1.2.20261206',
          body: 'Open your avatar project in VCC or ALCOM and add AvatarPoseLibrary (GeoXTen Mod). Required versions of VRChat SDK, NDMF, and Modular Avatar install with it.',
        },
      ],
      vccNote:
        'The package ID stays com.hhotatea.avatar-pose-library at version 1.2.20261206. Updating from HhotateA 1.2.44 keeps your existing scenes and prefabs.',
      pkgSteps: [
        {
          title: 'Install required dependencies first',
          body: 'Confirm that your Unity project already has VRChat Avatars SDK, NDMF, and Modular Avatar at or above the versions listed below.',
        },
        {
          title: 'Download the UnityPackage',
          body: 'Click "Download UnityPackage" at the top of this page or download it from the GeoXTen GitHub releases page.',
        },
        {
          title: 'Import into Unity',
          body: 'Drag the .unitypackage file into the Unity editor window, review the asset list, and click Import.',
        },
      ],
      pkgDepsLabel: 'Minimum package versions',
      cliIntro:
        'Run this command with vrc-get or the VPM CLI to register the VPM repository:',
      cliFollowup:
        'After adding the VPM repository, install com.hhotatea.avatar-pose-library in your avatar project.',
      copyCmd: 'Copy command',
    },
    freezeSection: {
      heading: 'Avatar freeze and PhysBone lock',
      lead: 'Toggle Avatar Freeze inside the Settings menu to lock your body, fingers, and PhysBones in world space while your viewpoint moves away.',
      tableHeaders: {
        feature: 'Component',
        cost: 'Synced cost',
        behavior: 'Behavior in VRChat',
      },
      rows: [
        {
          feature: 'Live 52-bone snapshot',
          cost: '1 bit',
          behavior:
            'Avatar Freeze captures standing, crouch, prone, VR, full-body tracking, and 30 finger bones using native VRCConstraint FreezeToWorld. A five-state controller resets the constraint cache on unfreeze so repeated freezes at new spots do not snap back.',
        },
        {
          feature: 'Pose switching while frozen',
          cost: '0 extra bits',
          behavior:
            'Switch Avatar Pose Library poses, variation radials, mirror, and speed while frozen. Returning a variation radial to 0 percent or turning the pose off restores the original frozen snapshot.',
        },
        {
          feature: 'Post-AAO PhysBone lock',
          cost: '0 extra bits',
          behavior:
            'This NDMF pass runs after Modular Avatar and Avatar Optimizer. It clears resetWhenDisabled before disabling every VRCPhysBone so hair, skirts, tails, and sleeves freeze in their current dynamic pose without snapping to rest.',
        },
        {
          feature: 'Optional late-join sync',
          cost: '12 bits, off by default',
          behavior:
            'Enable the Freeze Late-Join Sync checkbox in the Inspector to broadcast world coordinates and yaw within 512 meters at about 1 centimeter and under 0.25 degrees precision. Measurement contacts turn off after the first 5.8 second pass.',
        },
      ],
      menuHeading: 'Included expression menu icons',
      menuNote:
        'Five 2048 by 2048 pixel icons redesigned to stay readable next to VRChat radial percentages and badges.',
      icons: [
        {
          src: './icons/avatarFreeze.png',
          label: 'Avatar Freeze',
          note: 'Settings toggle',
        },
        {
          src: './icons/bodyRotation.png',
          label: 'Rotation',
          note: 'Submenu icon',
        },
        {
          src: './icons/bodyRotationX.png',
          label: 'Tilt X',
          note: 'Pitch radial',
        },
        {
          src: './icons/bodyRotationY.png',
          label: 'Tilt Y',
          note: 'Yaw radial',
        },
        {
          src: './icons/bodyRotationZ.png',
          label: 'Tilt Z',
          note: 'Roll radial',
        },
      ],
    },
    modSection: {
      heading: 'Other changes in GeoXTen Mod',
      lead: 'Built on HhotateA version 1.2.44 and shipped in version 1.2.20261206.',
      filesLabel: 'Modified files',
      items: [
        {
          id: 'smooth-transition',
          title: 'Zero-flick pose transitions',
          costTag: '0 extra bits',
          summary:
            'Cross-fade directly between poses over a configurable duration, 0.35 seconds by default.',
          detail:
            'AnimPoseMotion and AnimPoseFx route from AnyState directly to each Pose state. AnimPoseParam switches from Pose to Default and then Reserve without dropping AnimPoseFlag or AnimPosePlay to zero, which removes the one-frame rest flicker.',
          files: 'AnimationLayerBuilder.cs, AnimatorBuilder.cs, AvatarPoseLibraryEditor.cs',
        },
        {
          id: 'per-category-slider',
          title: 'Per-category variation slider',
          costTag: '0 extra bits',
          summary:
            'Pick a radial slider or toggle buttons independently for each pose category folder.',
          detail:
            'PoseCategory.useVariationSlider controls whether a category submenu shows a Radial Puppet or standard toggles. Category floats and toggle integers stay localOnly and write to the shared synced AnimPoseFlag parameter.',
          files: 'MenuBuilder.cs, ParameterBuilder.cs, AnimatorBuilder.cs',
        },
        {
          id: 'body-rotation-height',
          title: 'Body rotation and constraint height rig',
          costTag: 'Pose-gated',
          summary:
            'Tilt a pose along X, Y, and Z around the pose Hips bone and adjust vertical height without editing clips.',
          detail:
            'BodyRotationRigBuilder drives rotation and height through VRCConstraints instead of Armature transform curves. A post-Modular Avatar NDMF pass also assigns rootBone bounds, probeAnchor, and AlwaysAnimate culling on SkinnedMeshRenderers.',
          files: 'BodyRotationRigBuilder.cs, DataConvertPlugin.cs, APLBodyRotationPreviewDriver.cs',
        },
        {
          id: 'inspector-offline',
          title: 'Inspector foldouts and disabled upstream telemetry',
          costTag: 'Editor only',
          summary:
            'Category pose lists start collapsed, keep foldout state across edits, and make no external network calls on import.',
          detail:
            'AvatarPoseLibraryEditor preserves category and pose foldout keys across SerializedObject edits and fixes out-of-range list inserts. TelemetryConfiguration.asset and LatestVersionService disable upstream Google Apps Script requests so fresh Unity imports emit no timeout warnings.',
          files: 'AvatarPoseLibraryEditor.cs, TelemetryConfiguration.asset, TelemetrySupport.cs',
        },
      ],
    },
    coreSection: {
      heading: 'Original Avatar Pose Library features',
      lead: 'Every feature from HhotateA 1.2.44 works with existing pose prefabs.',
      items: [
        {
          title: 'Low parameter count',
          description:
            'Avatar Pose Library combines pose menus into compact integer parameters to preserve VRChat avatar memory.',
        },
        {
          title: 'Automatic pose thumbnails',
          description:
            'The editor captures a preview image for each clip and assigns it to the expression menu.',
        },
        {
          title: 'Per-pose tracking locks',
          description:
            'Control tracking targets per clip, such as hands, head, or full body.',
        },
        {
          title: 'Non-destructive components',
          description:
            'Store configuration on Unity components so pose libraries work as reusable prefabs.',
        },
        {
          title: 'Subtle motion synthesis',
          description:
            'The builder converts single-frame poses into gentle motion suited for VRChat photos and video.',
        },
        {
          title: 'MIT license',
          description:
            'Redistribute compatible poses and animations in free or commercial projects without permission.',
        },
      ],
    },
    gallery: {
      heading: 'Compatible BOOTH items',
      lead: 'Pose packs registered in the official Avatar Pose Library catalog by HhotateA.',
      pause: 'Pause',
      play: 'Resume',
      registerForm: 'Register a BOOTH item',
      loading: 'Loading BOOTH catalog...',
      error: 'Could not load the BOOTH item list right now.',
      retry: 'Retry',
      fallbackNote: 'Showing the local catalog snapshot because the live BOOTH feed did not respond.',
    },
    footer: {
      originalBy: 'Original Avatar Pose Library by',
      originalName: 'HhotateA',
      coCreatorsLabel: 'Credits:',
      logoBy: 'Logo by',
      storeBy: 'Store by',
      forkBy: 'GeoXTen Mod and VPM repository maintained by GeoXTen.',
      license: 'MIT license',
      privacy: 'Privacy policy',
      upstreamRepo: 'Upstream repository',
    },
  },
  ja: {
    nav: {
      install: '導入方法',
      changes: '変更点',
      gallery: '対応商品',
      github: 'GitHub',
      menuOpen: 'メニューを開く',
      menuClose: 'メニューを閉じる',
      themeToDark: 'ダークテーマに切り替え',
      themeToLight: 'ライトテーマに切り替え',
    },
    hero: {
      eyebrow: 'HhotateA 版 Avatar Pose Library の GeoXTen Mod フォーク',
      headline: '生ポーズと PhysBone を固定できる VRChat ポーズツール。',
      description:
        'HhotateA 氏制作の Avatar Pose Library をベースにした GeoXTen Mod の VPM リポジトリです。アバター固定、ポスト AAO の PhysBone 静止、スムーズなポーズ遷移、カテゴリ別バリエーションスライダーを追加しています。',
      addToVcc: 'VCC または ALCOM に追加',
      downloadUnityPkg: 'UnityPackage をダウンロード',
      manual: '公式 Wiki',
      discordLabel: 'HhotateA 公式 Discord',
      boothLabel: 'BOOTH で原作を支援',
      vpmUrlLabel: 'VPM リポジトリ URL',
      copyUrl: 'URL をコピー',
      copied: 'コピー済み',
      releaseFallback: 'GitHub Releases を開く',
    },
    manifest: {
      heading: 'パッケージ情報',
      loading: 'index.json を読み込み中...',
      errorTitle: 'index.json を読み込めませんでした',
      errorBody:
        '通信状況を確認するか、index.json を直接開いてください。上の URL をそのまま VCC または ALCOM へ登録できます。',
      retry: '再読み込み',
      empty: 'index.json に登録済みパッケージがありません。',
      packageId: 'パッケージ ID',
      displayName: '表示名',
      version: 'バージョン',
      unityTarget: '対象 Unity',
      author: '作者',
      dependencies: '依存パッケージ',
      technicalDetails: 'SHA-256 と直接リンク',
      shaLabel: 'Zip SHA-256',
      copySha: 'SHA-256 をコピー',
      directZip: 'VPM zip をダウンロード',
      rawJson: 'index.json を開く',
    },
    install: {
      heading: '導入方法',
      lead: 'VCC または ALCOM から追加すると VRChat SDK、NDMF、Modular Avatar が自動で解決されます。UnityPackage の手動インポートにも対応しています。',
      tabs: {
        vcc: 'VCC または ALCOM',
        unitypackage: 'UnityPackage',
        cli: 'VPM CLI',
      },
      vccSteps: [
        {
          title: 'VPM リポジトリを登録する',
          body: '上の「VCC または ALCOM に追加」をクリックします。手動の場合は Settings、Packages、Add Repository の順に開き index.json の URL を貼り付けてください。',
        },
        {
          title: 'Selected Repos で有効にする',
          body: 'Selected Repos で「Avatar Pose Library (GeoXTen Mod)」にチェックが入っていることを確認します。',
        },
        {
          title: 'バージョン 1.2.20261206 を導入する',
          body: '対象のアバタープロジェクトを開き、AvatarPoseLibrary (GeoXTen Mod) を追加します。必要な VRChat SDK、NDMF、Modular Avatar も自動で導入されます。',
        },
      ],
      vccNote:
        'パッケージ ID は com.hhotatea.avatar-pose-library のまま、バージョン 1.2.20261206 として配布します。HhotateA 版 1.2.44 から更新しても既存シーンとプレハブを維持します。',
      pkgSteps: [
        {
          title: '依存パッケージを先に導入する',
          body: '下記の VRChat Avatars SDK、NDMF、Modular Avatar がプロジェクトに入っていることを確認します。',
        },
        {
          title: 'UnityPackage をダウンロードする',
          body: 'ページ上部の「UnityPackage をダウンロード」または GeoXTen の GitHub Releases から最新ファイルを取得します。',
        },
        {
          title: 'Unity へインポートする',
          body: '.unitypackage を Unity エディタへドラッグし、一覧を確認して Import をクリックします。',
        },
      ],
      pkgDepsLabel: '必要な依存バージョン',
      cliIntro:
        'vrc-get または VPM CLI で VPM リポジトリを追加するには次のコマンドを実行します:',
      cliFollowup:
        '追加後、アバタープロジェクトで com.hhotatea.avatar-pose-library をインストールしてください。',
      copyCmd: 'コマンドをコピー',
    },
    freezeSection: {
      heading: 'アバター固定と PhysBone 静止',
      lead: 'Settings メニューの Avatar Freeze をオンにすると、体・指・PhysBone をワールド座標に固定したまま透明状態で自由に移動できます。',
      tableHeaders: {
        feature: '機能',
        cost: '同期コスト',
        behavior: 'VRChat 上での動作',
      },
      rows: [
        {
          feature: '52 ボーン生ポーズ固定',
          cost: '1 bit',
          behavior:
            '立ち、しゃがみ、伏せ、VR、フルトラ、両手 30 指ボーンをネイティブ VRCConstraint の FreezeToWorld でそのまま固定します。解除時にキャッシュを自動消去するため、別の場所へ移動して再固定しても前の場所へ戻りません。',
        },
        {
          feature: '固定中のポーズ切替と復帰',
          cost: '追加 0 bit',
          behavior:
            '固定したまま離れた場所からポーズ、バリエーションラジアル、ミラー、再生速度を切り替えられます。ラジアルを 0% に戻すかポーズを解除すると最初に固定した姿勢へ戻ります。',
        },
        {
          feature: 'ポスト AAO PhysBone 静止',
          cost: '追加 0 bit',
          behavior:
            'Modular Avatar と Avatar Optimizer の処理後に組み込みます。無効化前に resetWhenDisabled をオフにするため、髪・スカート・尻尾・袖が T ポーズへ戻らず空中の揺れポーズのまま静止します。',
        },
        {
          feature: '途中参加プレイヤー同期',
          cost: '12 bit、既定オフ',
          behavior:
            'Inspector の Freeze Late-Join Sync をオンにすると、半径 512m の範囲で約 1cm・0.25 度未満の精度で固定座標と向きを途中参加プレイヤーへ同期します。初回約 5.8 秒の計測後に Contact は自動停止します。',
        },
      ],
      menuHeading: '同梱の Expression Menu アイコン',
      menuNote:
        'VRChat のラジアル表示やバッジと重なっても判別しやすい 2048x2048 の統一アイコンを 5 種類同梱しています。',
      icons: [
        {
          src: './icons/avatarFreeze.png',
          label: 'Avatar Freeze',
          note: 'Settings トグル',
        },
        {
          src: './icons/bodyRotation.png',
          label: 'Rotation',
          note: 'サブメニュー',
        },
        {
          src: './icons/bodyRotationX.png',
          label: 'Tilt X',
          note: 'X 軸ラジアル',
        },
        {
          src: './icons/bodyRotationY.png',
          label: 'Tilt Y',
          note: 'Y 軸ラジアル',
        },
        {
          src: './icons/bodyRotationZ.png',
          label: 'Tilt Z',
          note: 'Z 軸ラジアル',
        },
      ],
    },
    modSection: {
      heading: 'GeoXTen Mod のその他の変更点',
      lead: 'HhotateA 版 1.2.44 をベースにバージョン 1.2.20261206 へ組み込んだ機能です。',
      filesLabel: '主な変更ファイル',
      items: [
        {
          id: 'smooth-transition',
          title: 'ちらつきのないスムーズなポーズ遷移',
          costTag: '追加 0 bit',
          summary:
            '既定 0.35 秒の設定可能なクロスフェード時間でポーズ間を直接遷移します。',
          detail:
            'AnimPoseMotion と AnimPoseFx で AnyState から各 Pose へ直接遷移します。AnimPoseParam は Pose から Default、Reserve へ切り替えるため AnimPoseFlag と AnimPosePlay が一瞬 0 に落ちず、立ち姿勢フリックが発生しません。',
          files: 'AnimationLayerBuilder.cs, AnimatorBuilder.cs, AvatarPoseLibraryEditor.cs',
        },
        {
          id: 'per-category-slider',
          title: 'カテゴリ別バリエーションスライダー',
          costTag: '追加 0 bit',
          summary:
            'カテゴリフォルダ単位でラジアルスライダーと通常トグルを個別に選べます。',
          detail:
            'PoseCategory.useVariationSlider でサブメニュー形式を切り替えます。カテゴリ別の Float と Int はすべて localOnly とし、単一の同期済み AnimPoseFlag へ書き込みます。',
          files: 'MenuBuilder.cs, ParameterBuilder.cs, AnimatorBuilder.cs',
        },
        {
          id: 'body-rotation-height',
          title: '体の回転リグとコンストレイント高さ調整',
          costTag: 'ポーズ連動',
          summary:
            '各ポーズの Hips を基準に X・Y・Z 軸へ傾け、高さオフセットもクリップ編集なしで調整できます。',
          detail:
            'BodyRotationRigBuilder が VRCConstraint で回転と高さを制御するため Humanoid マッスルと競合しません。Modular Avatar 統合後の NDMF パスで SkinnedMeshRenderer の bounds、probeAnchor、AlwaysAnimate も自動補正します。',
          files: 'BodyRotationRigBuilder.cs, DataConvertPlugin.cs, APLBodyRotationPreviewDriver.cs',
        },
        {
          id: 'inspector-offline',
          title: 'Inspector 折りたたみ維持と外部通信の無効化',
          costTag: 'Editor のみ',
          summary:
            'カテゴリのポーズ一覧は既定で折りたたみ表示となり、編集後も開閉状態を保持します。新規導入時のタイムアウト警告も抑止しています。',
          detail:
            'AvatarPoseLibraryEditor で折りたたみキーを維持しリスト境界エラーを修正しました。さらに TelemetryConfiguration.asset と LatestVersionService で上流 Google Apps Script への通信を無効化し、オフラインや新規プロジェクトでも警告なしでインポートできます。',
          files: 'AvatarPoseLibraryEditor.cs, TelemetryConfiguration.asset, TelemetrySupport.cs',
        },
      ],
    },
    coreSection: {
      heading: 'Avatar Pose Library の基本機能',
      lead: 'HhotateA 版 1.2.44 のすべての機能と既存プレハブの互換性を維持しています。',
      items: [
        {
          title: '少ないパラメーター消費',
          description:
            '複数のポーズメニューを最小限の Int パラメーターへ統合し、アバターのメモリ消費を抑えます。',
        },
        {
          title: 'サムネイル自動撮影',
          description:
            'ポーズごとに自動でサムネイルを撮影し、Expression Menu アイコンへ割り当てます。',
        },
        {
          title: 'ポーズ別のトラッキング制御',
          description:
            '指だけを残す設定や全身トラッキング停止など、クリップ単位で制御できます。',
        },
        {
          title: '非破壊コンポーネント設計',
          description:
            '設定はコンポーネントに完結するため、プレハブとして別のアバターへそのまま再利用できます。',
        },
        {
          title: '自然な揺らぎモーション変換',
          description:
            '静止ポーズを写真や動画撮影に適した自然な動きへ自動変換します。',
        },
        {
          title: 'MIT ライセンス',
          description:
            '商用・非商用を問わず、対応ポーズやアニメーションの配布に許諾なしで組み込めます。',
        },
      ],
    },
    gallery: {
      heading: '対応 BOOTH 商品',
      lead: 'HhotateA 氏の公式 Avatar Pose Library カタログに登録されているポーズ集です。',
      pause: '一時停止',
      play: '再開',
      registerForm: '対応商品を登録する',
      loading: 'BOOTH カタログを読み込み中...',
      error: 'BOOTH 商品一覧を読み込めませんでした。',
      retry: '再読み込み',
      fallbackNote: '外部フィードに接続できなかったためローカルのスナップショットを表示しています。',
    },
    footer: {
      originalBy: '原作 Avatar Pose Library:',
      originalName: 'ほたてねこまじん (HhotateA)',
      coCreatorsLabel: '制作協力:',
      logoBy: 'ロゴ',
      storeBy: 'ストア',
      forkBy: 'GeoXTen Mod と VPM リポジトリは GeoXTen が管理しています。',
      license: 'MIT ライセンス',
      privacy: 'プライバシーポリシー',
      upstreamRepo: '原作リポジトリ',
    },
  },
};
