const REPO_API = 'https://api.github.com/repos/GeoXTen/AvatarPoseLibrary';
const DEFAULT_VPM_URL = 'https://geoxten.github.io/AvatarPoseLibrary/index.json';

window.addEventListener('DOMContentLoaded', () => {
  // 1. Copy VPM JSON URL button
  const copyBtn = document.getElementById('btn-copy-url');
  const copyLabel = document.getElementById('copy-label');
  if (copyBtn && copyLabel) {
    let resetTimer = null;
    copyBtn.addEventListener('click', async () => {
      const url = copyBtn.getAttribute('data-url') || DEFAULT_VPM_URL;
      try {
        await navigator.clipboard.writeText(url);
      } catch (_) {
        const input = document.createElement('textarea');
        input.value = url;
        input.style.position = 'fixed';
        input.style.opacity = '0';
        document.body.appendChild(input);
        input.select();
        document.execCommand('copy');
        document.body.removeChild(input);
      }
      copyBtn.classList.add('copied');
      copyLabel.textContent = 'Copied VPM URL!';
      clearTimeout(resetTimer);
      resetTimer = setTimeout(() => {
        copyBtn.classList.remove('copied');
        copyLabel.textContent = 'Copy VPM JSON URL';
      }, 2200);
    });
  }

  // 2. Load live VPM listing metadata from index.json
  fetch('index.json', { cache: 'no-store' })
    .then(res => (res.ok ? res.json() : null))
    .then(listing => {
      if (!listing) return;

      const listingUrl = listing.url || DEFAULT_VPM_URL;
      const vpmUrlText = document.getElementById('vpm-url-text');
      const addVccBtn = document.getElementById('btn-add-vcc');
      const listingIdEl = document.getElementById('listing-id');

      if (vpmUrlText) vpmUrlText.textContent = listingUrl;
      if (copyBtn) copyBtn.setAttribute('data-url', listingUrl);
      if (addVccBtn) addVccBtn.href = `vcc://vpm/addRepo?url=${encodeURIComponent(listingUrl)}`;
      if (listingIdEl && listing.id) listingIdEl.textContent = listing.id;

      const packages = listing.packages || {};
      const pkgKeys = Object.keys(packages);
      if (pkgKeys.length === 0) return;

      const pkgId = pkgKeys[0];
      const versions = packages[pkgId]?.versions || {};
      const versionKeys = Object.keys(versions);
      if (versionKeys.length === 0) return;

      // Pick highest version key (lexicographic fallback for semver)
      const latestKey = versionKeys.sort((a, b) => a.localeCompare(b, undefined, { numeric: true })).pop();
      const pkg = versions[latestKey];
      if (!pkg) return;

      const versionPill = document.getElementById('latest-version-pill');
      const pkgNameEl = document.getElementById('pkg-display-name');
      const pkgIdEl = document.getElementById('pkg-id');
      const pkgVerEl = document.getElementById('pkg-version');
      const pkgDescEl = document.getElementById('pkg-desc');
      const pkgZipLink = document.getElementById('pkg-zip-link');
      const pkgDepsEl = document.getElementById('pkg-deps');

      if (versionPill) versionPill.textContent = `VPM v${pkg.version}`;
      if (pkgNameEl && pkg.displayName) pkgNameEl.textContent = pkg.displayName;
      if (pkgIdEl && pkg.name) pkgIdEl.textContent = pkg.name;
      if (pkgVerEl && pkg.version) pkgVerEl.textContent = `v${pkg.version}`;
      if (pkgDescEl && pkg.description) pkgDescEl.textContent = pkg.description;
      if (pkgZipLink && pkg.url) pkgZipLink.href = pkg.url;

      if (pkgDepsEl && pkg.vpmDependencies) {
        pkgDepsEl.innerHTML = '';
        Object.entries(pkg.vpmDependencies).forEach(([depName, depVer]) => {
          const span = document.createElement('span');
          span.className = 'dep-chip';
          span.textContent = `${depName} ${depVer}`;
          pkgDepsEl.appendChild(span);
        });
      }
    })
    .catch(err => console.warn('Could not load index.json:', err));

  // 3. Load latest GitHub Release for UnityPackage direct download & tag badge
  const unityBtn = document.getElementById('btn-unitypackage');
  const releasePill = document.getElementById('latest-release-pill');
  fetch(`${REPO_API}/releases/latest`)
    .then(res => (res.ok ? res.json() : null))
    .then(release => {
      if (!release) return;
      if (releasePill && release.tag_name) {
        releasePill.textContent = `Release ${release.tag_name}`;
      }
      if (unityBtn && Array.isArray(release.assets)) {
        const unityAsset = release.assets.find(a => a.name.endsWith('.unitypackage'));
        if (unityAsset) {
          unityBtn.href = unityAsset.browser_download_url;
          unityBtn.title = `Download ${unityAsset.name}`;
        }
      }
    })
    .catch(() => {
      if (releasePill) releasePill.textContent = 'Latest Release';
    });
});
