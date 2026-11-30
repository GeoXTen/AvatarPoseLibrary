import { useCallback, useEffect, useMemo, useRef, useState } from 'react';
import { BoothGallery } from './components/BoothGallery';
import { CopyButton } from './components/CopyButton';
import {
  CloseIcon,
  DiscordMark,
  DownloadIcon,
  GitHubMark,
  MenuIcon,
  PlusSquareIcon,
} from './components/Icons';
import { ModShowcase } from './components/ModShowcase';
import { SlidingTabs, type TabItem } from './components/SlidingTabs';
import {
  VpmManifestCard,
  type VpmManifestData,
  type VpmPackageVersion,
} from './components/VpmManifestCard';
import { COPY, LINKS, type Lang } from './data/siteData';

interface GitHubReleaseAsset {
  name: string;
  browser_download_url: string;
}

interface GitHubReleaseResponse {
  tag_name?: string;
  assets?: GitHubReleaseAsset[];
}

interface VpmIndexJson {
  name?: string;
  id?: string;
  author?: string;
  url?: string;
  packages?: Record<
    string,
    {
      versions?: Record<string, VpmPackageVersion>;
    }
  >;
}

function compareSemverDesc(a: string, b: string): number {
  const pa = a.split('-')[0].split('.').map(Number);
  const pb = b.split('-')[0].split('.').map(Number);
  for (let i = 0; i < Math.max(pa.length, pb.length); i += 1) {
    const diff = (pb[i] || 0) - (pa[i] || 0);
    if (diff !== 0) return diff;
  }
  return b.localeCompare(a);
}

function detectInitialLang(): Lang {
  if (typeof navigator !== 'undefined' && navigator.language) {
    if (navigator.language.toLowerCase().startsWith('ja')) {
      return 'ja';
    }
  }
  return 'en';
}

export function App() {
  const [lang, setLang] = useState<Lang>(detectInitialLang);
  const [mobileMenuOpen, setMobileMenuOpen] = useState(false);
  const menuButtonRef = useRef<HTMLButtonElement | null>(null);

  const [manifestStatus, setManifestStatus] = useState<
    'loading' | 'ready' | 'error'
  >('loading');
  const [manifestData, setManifestData] = useState<VpmManifestData | null>(null);

  const [unityPkgUrl, setUnityPkgUrl] = useState<string>(
    LINKS.githubLatestRelease,
  );
  const [unityPkgName, setUnityPkgName] = useState<string>('');
  const [releaseTag, setReleaseTag] = useState<string>('');

  const copy = COPY[lang];

  useEffect(() => {
    document.documentElement.lang = lang;
  }, [lang]);

  // Close mobile nav drawer with Escape and return focus to trigger (R-32)
  useEffect(() => {
    if (!mobileMenuOpen) return;
    const onKeyDown = (e: KeyboardEvent) => {
      if (e.key === 'Escape') {
        setMobileMenuOpen(false);
        menuButtonRef.current?.focus();
      }
    };
    window.addEventListener('keydown', onKeyDown);
    return () => window.removeEventListener('keydown', onKeyDown);
  }, [mobileMenuOpen]);

  const fetchManifest = useCallback(async () => {
    setManifestStatus('loading');
    const urls = ['./index.json', LINKS.listingUrl];
    for (const url of urls) {
      try {
        const res = await fetch(url, { cache: 'no-store' });
        if (!res.ok) continue;
        const raw = (await res.json()) as VpmIndexJson;
        const pkgMap = raw.packages ?? {};
        const firstPkgKey = Object.keys(pkgMap)[0];
        let latestPackage: VpmPackageVersion | null = null;
        if (firstPkgKey) {
          const versionsMap = pkgMap[firstPkgKey]?.versions ?? {};
          const sortedVersions = Object.keys(versionsMap).sort(compareSemverDesc);
          if (sortedVersions.length > 0) {
            latestPackage = versionsMap[sortedVersions[0]];
          }
        }
        setManifestData({
          name: raw.name,
          id: raw.id,
          author: raw.author,
          url: raw.url,
          latestPackage,
        });
        setManifestStatus('ready');
        return;
      } catch {
        // Try next fallback URL
      }
    }
    setManifestStatus('error');
  }, []);

  useEffect(() => {
    void fetchManifest();
  }, [fetchManifest]);

  useEffect(() => {
    let active = true;
    fetch(LINKS.githubLatestApi)
      .then((res) => {
        if (!res.ok) throw new Error(`HTTP ${res.status}`);
        return res.json() as Promise<GitHubReleaseResponse>;
      })
      .then((data) => {
        if (!active) return;
        if (data.tag_name) {
          setReleaseTag(data.tag_name);
        }
        const pkgAsset = data.assets?.find((a) =>
          a.name.endsWith('.unitypackage'),
        );
        if (pkgAsset) {
          setUnityPkgUrl(pkgAsset.browser_download_url);
          setUnityPkgName(pkgAsset.name);
        }
      })
      .catch(() => {
        // Fallback to LINKS.githubLatestRelease stays active
      });
    return () => {
      active = false;
    };
  }, []);

  const installTabs: TabItem<'vcc' | 'unitypackage' | 'cli'>[] = useMemo(
    () => [
      {
        id: 'vcc',
        label: copy.install.tabs.vcc,
        content: (
          <div className="apl-install-pane">
            <ol className="apl-step-list">
              {copy.install.vccSteps.map((step, idx) => (
                <li key={step.title} className="apl-step-item">
                  <span className="apl-step-num apl-mono">0{idx + 1}</span>
                  <div>
                    <h4 className="apl-step-title">{step.title}</h4>
                    <p className="apl-step-body">{step.body}</p>
                  </div>
                </li>
              ))}
            </ol>
            <p className="apl-install-note">{copy.install.vccNote}</p>
          </div>
        ),
      },
      {
        id: 'unitypackage',
        label: copy.install.tabs.unitypackage,
        content: (
          <div className="apl-install-pane">
            <ol className="apl-step-list">
              {copy.install.pkgSteps.map((step, idx) => (
                <li key={step.title} className="apl-step-item">
                  <span className="apl-step-num apl-mono">0{idx + 1}</span>
                  <div>
                    <h4 className="apl-step-title">{step.title}</h4>
                    <p className="apl-step-body">{step.body}</p>
                  </div>
                </li>
              ))}
            </ol>
            <div className="apl-deps-inline">
              <p className="apl-subhead">{copy.install.pkgDepsLabel}</p>
              <ul className="apl-dep-list">
                <li className="apl-dep-item">
                  <span className="apl-mono">com.vrchat.avatars</span>
                  <span className="apl-mono apl-dep-ver">&gt;= 3.8.0</span>
                </li>
                <li className="apl-dep-item">
                  <span className="apl-mono">nadena.dev.ndmf</span>
                  <span className="apl-mono apl-dep-ver">&gt;= 1.7.9</span>
                </li>
                <li className="apl-dep-item">
                  <span className="apl-mono">nadena.dev.modular-avatar</span>
                  <span className="apl-mono apl-dep-ver">&gt;= 1.12.5</span>
                </li>
              </ul>
            </div>
          </div>
        ),
      },
      {
        id: 'cli',
        label: copy.install.tabs.cli,
        content: (
          <div className="apl-install-pane">
            <p className="apl-step-body">{copy.install.cliIntro}</p>
            <div className="apl-code-row">
              <code className="apl-mono">{LINKS.vpmCliCmd}</code>
              <CopyButton
                value={LINKS.vpmCliCmd}
                label={copy.install.copyCmd}
                copiedLabel={copy.hero.copied}
              />
            </div>
            <p className="apl-install-note">{copy.install.cliFollowup}</p>
          </div>
        ),
      },
    ],
    [copy],
  );

  const displayedVersion =
    releaseTag ||
    (manifestData?.latestPackage?.version
      ? `v${manifestData.latestPackage.version}`
      : '');

  return (
    <div className="apl-shell">
      <a href="#main-content" className="apl-skip-link">
        Skip to content
      </a>

      <header className="apl-header">
        <div className="apl-container apl-header-inner">
          <a href="./" className="apl-brand">
            <img
              src="./icon.ico"
              alt=""
              width={28}
              height={28}
              className="apl-brand-icon"
            />
            <span className="apl-brand-name">AvatarPoseLibrary</span>
          </a>

          <nav className="apl-nav-desktop" aria-label="Primary">
            <a href="#install" className="apl-nav-link">
              {copy.nav.install}
            </a>
            <a href="#changes" className="apl-nav-link">
              {copy.nav.changes}
            </a>
            <a href="#gallery" className="apl-nav-link">
              {copy.nav.gallery}
            </a>
            <a
              href={LINKS.githubRepo}
              target="_blank"
              rel="noopener noreferrer"
              className="apl-nav-link apl-nav-github"
            >
              <GitHubMark className="apl-nav-icon" />
              <span>{copy.nav.github}</span>
            </a>
          </nav>

          <div className="apl-header-controls">
            <div className="apl-lang-switch" role="group" aria-label="Language">
              <button
                type="button"
                className="apl-lang-btn"
                aria-pressed={lang === 'en'}
                onClick={() => setLang('en')}
              >
                EN
              </button>
              <button
                type="button"
                className="apl-lang-btn"
                aria-pressed={lang === 'ja'}
                onClick={() => setLang('ja')}
              >
                日本語
              </button>
            </div>

            <button
              ref={menuButtonRef}
              type="button"
              className="apl-mobile-trigger"
              aria-expanded={mobileMenuOpen}
              aria-controls="mobile-nav-drawer"
              aria-label={mobileMenuOpen ? copy.nav.menuClose : copy.nav.menuOpen}
              onClick={() => setMobileMenuOpen((prev) => !prev)}
            >
              {mobileMenuOpen ? (
                <CloseIcon className="apl-menu-icon" />
              ) : (
                <MenuIcon className="apl-menu-icon" />
              )}
            </button>
          </div>
        </div>

        {mobileMenuOpen && (
          <nav
            id="mobile-nav-drawer"
            className="apl-nav-mobile"
            aria-label="Mobile Navigation"
          >
            <div className="apl-container apl-nav-mobile-list">
              <a
                href="#install"
                className="apl-nav-mobile-link"
                onClick={() => setMobileMenuOpen(false)}
              >
                {copy.nav.install}
              </a>
              <a
                href="#changes"
                className="apl-nav-mobile-link"
                onClick={() => setMobileMenuOpen(false)}
              >
                {copy.nav.changes}
              </a>
              <a
                href="#gallery"
                className="apl-nav-mobile-link"
                onClick={() => setMobileMenuOpen(false)}
              >
                {copy.nav.gallery}
              </a>
              <a
                href={LINKS.githubRepo}
                target="_blank"
                rel="noopener noreferrer"
                className="apl-nav-mobile-link"
                onClick={() => setMobileMenuOpen(false)}
              >
                {copy.nav.github}
              </a>
            </div>
          </nav>
        )}
      </header>

      <main id="main-content">
        <section className="apl-hero">
          <div className="apl-container apl-hero-inner">
            <img
              src="./banner.png"
              alt="Avatar Pose Library"
              width={4501}
              height={2048}
              fetchPriority="high"
              decoding="sync"
              className="apl-hero-banner"
            />

            <h1 className="apl-hero-title">{copy.hero.title}</h1>

            <p className="apl-hero-meta">
              <span>{copy.hero.forkNote}</span>
              {displayedVersion && (
                <code className="apl-mono apl-inline-ver">{displayedVersion}</code>
              )}
            </p>

            <p className="apl-hero-desc">{copy.hero.description}</p>

            <div className="apl-hero-actions">
              <a href={LINKS.vccAddUrl} className="apl-btn-primary">
                <PlusSquareIcon className="apl-btn-icon" />
                <span>{copy.hero.addToVcc}</span>
              </a>

              <a
                href={unityPkgUrl}
                className="apl-btn-secondary"
                title={
                  unityPkgName
                    ? `Download ${unityPkgName}`
                    : copy.hero.releaseFallback
                }
              >
                <DownloadIcon className="apl-btn-icon" />
                <span>{copy.hero.downloadUnityPkg}</span>
              </a>

              <a
                href={LINKS.wikiUrl}
                target="_blank"
                rel="noopener noreferrer"
                className="apl-btn-ghost"
              >
                {copy.hero.manual}
              </a>
            </div>

            <div className="apl-vpm-bar">
              <label htmlFor="vpm-listing-url" className="apl-vpm-label">
                {copy.hero.vpmUrlLabel}
              </label>
              <div className="apl-vpm-input-row">
                <input
                  id="vpm-listing-url"
                  type="text"
                  readOnly
                  value={LINKS.listingUrl}
                  onFocus={(e) => e.currentTarget.select()}
                  className="apl-vpm-input apl-mono"
                />
                <CopyButton
                  value={LINKS.listingUrl}
                  label={copy.hero.copyUrl}
                  copiedLabel={copy.hero.copied}
                  showText
                  className="apl-vpm-copy-btn"
                />
              </div>
            </div>

            <div className="apl-community-row">
              <a
                href={LINKS.discordUrl}
                target="_blank"
                rel="noopener noreferrer"
                className="apl-community-link"
              >
                <DiscordMark className="apl-community-icon" />
                <span>{copy.hero.discordLabel}</span>
              </a>
              <span className="apl-divider-dot" aria-hidden="true">
                /
              </span>
              <a
                href={LINKS.boothDonationUrl}
                target="_blank"
                rel="noopener noreferrer"
                className="apl-community-link"
              >
                <span>{copy.hero.boothLabel}</span>
              </a>
            </div>
          </div>
        </section>

        <section id="install" className="apl-section apl-install-section">
          <div className="apl-container">
            <div className="apl-section-header">
              <h2 className="apl-section-title">{copy.install.heading}</h2>
              <p className="apl-section-lead">{copy.install.lead}</p>
            </div>

            <div className="apl-install-split">
              <div className="apl-panel">
                <SlidingTabs
                  items={installTabs}
                  ariaLabel={copy.install.heading}
                  defaultValue="vcc"
                />
              </div>

              <VpmManifestCard
                status={manifestStatus}
                data={manifestData}
                onRetry={() => void fetchManifest()}
                copy={copy.manifest}
                copiedLabel={copy.hero.copied}
              />
            </div>
          </div>
        </section>

        <ModShowcase modCopy={copy.modSection} coreCopy={copy.coreSection} />

        <BoothGallery copy={copy.gallery} />
      </main>

      <footer className="apl-footer">
        <div className="apl-container apl-footer-inner">
          <div className="apl-footer-credits">
            <p>
              {copy.footer.originalBy}{' '}
              <a
                href={LINKS.upstreamSite}
                target="_blank"
                rel="noopener noreferrer"
              >
                {copy.footer.originalName}
              </a>
            </p>
            <p className="apl-footer-sub">
              <span>{copy.footer.coCreatorsPrefix}</span>{' '}
              <span>{copy.footer.logoBy}</span>{' '}
              <a
                href={LINKS.lowteqUrl}
                target="_blank"
                rel="noopener noreferrer"
              >
                lowteq
              </a>
              {' / '}
              <span>{copy.footer.storeBy}</span>{' '}
              <a
                href={LINKS.meronFarmUrl}
                target="_blank"
                rel="noopener noreferrer"
              >
                meron-farm
              </a>
            </p>
            <p className="apl-footer-sub">{copy.footer.forkBy}</p>
          </div>

          <div className="apl-footer-links">
            <a
              href={LINKS.upstreamRepo}
              target="_blank"
              rel="noopener noreferrer"
            >
              {copy.footer.upstreamRepo}
            </a>
            <a
              href={LINKS.licenseUrl}
              target="_blank"
              rel="noopener noreferrer"
            >
              {copy.footer.license}
            </a>
            <a href={LINKS.privacyUrl}>{copy.footer.privacy}</a>
          </div>
        </div>
      </footer>
    </div>
  );
}
export default App;
