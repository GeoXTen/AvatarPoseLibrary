import { useState } from 'react';
import { LINKS, type SiteCopy } from '../data/siteData';
import { CopyButton } from './CopyButton';
import { ChevronDownIcon, DownloadIcon } from './Icons';

export interface VpmPackageVersion {
  name: string;
  displayName?: string;
  version: string;
  unity?: string;
  description?: string;
  url?: string;
  zipSHA256?: string;
  vpmDependencies?: Record<string, string>;
  author?: {
    name?: string;
    url?: string;
  };
}

export interface VpmManifestData {
  name?: string;
  id?: string;
  author?: string;
  url?: string;
  latestPackage: VpmPackageVersion | null;
}

interface VpmManifestCardProps {
  status: 'loading' | 'ready' | 'error';
  data: VpmManifestData | null;
  onRetry: () => void;
  copy: SiteCopy['manifest'];
  copiedLabel: string;
}

export function VpmManifestCard({
  status,
  data,
  onRetry,
  copy,
  copiedLabel,
}: VpmManifestCardProps) {
  const [detailsOpen, setDetailsOpen] = useState(false);

  return (
    <aside className="apl-sheet apl-manifest-sheet" aria-label={copy.heading}>
      <div className="apl-sheet-head">
        <h2 className="apl-sheet-title">{copy.heading}</h2>
        {status === 'ready' && data?.latestPackage && (
          <span className="apl-ver-pill apl-mono">
            {data.latestPackage.version}
          </span>
        )}
      </div>

      {status === 'loading' && (
        <div className="apl-manifest-state" role="status" aria-live="polite">
          <div className="apl-skeleton-row" />
          <div className="apl-skeleton-row apl-skeleton-short" />
          <div className="apl-skeleton-row" />
          <p className="apl-state-note">{copy.loading}</p>
        </div>
      )}

      {status === 'error' && (
        <div className="apl-manifest-state" role="alert">
          <p className="apl-state-title">{copy.errorTitle}</p>
          <p className="apl-state-note">{copy.errorBody}</p>
          <div className="apl-state-actions">
            <button
              type="button"
              onClick={onRetry}
              className="apl-btn-secondary apl-btn-compact"
            >
              {copy.retry}
            </button>
            <a
              href={LINKS.listingUrl}
              target="_blank"
              rel="noopener noreferrer"
              className="apl-text-link"
            >
              {copy.rawJson}
            </a>
          </div>
        </div>
      )}

      {status === 'ready' && (!data || !data.latestPackage) && (
        <div className="apl-manifest-state">
          <p className="apl-state-note">{copy.empty}</p>
        </div>
      )}

      {status === 'ready' && data?.latestPackage && (
        <div className="apl-manifest-body">
          <dl className="apl-kv-list">
            <div className="apl-kv-row">
              <dt>{copy.packageId}</dt>
              <dd className="apl-mono">{data.latestPackage.name}</dd>
            </div>
            {data.latestPackage.displayName && (
              <div className="apl-kv-row">
                <dt>{copy.displayName}</dt>
                <dd>{data.latestPackage.displayName}</dd>
              </div>
            )}
            <div className="apl-kv-row">
              <dt>{copy.version}</dt>
              <dd className="apl-mono">{data.latestPackage.version}</dd>
            </div>
            <div className="apl-kv-row">
              <dt>{copy.unityTarget}</dt>
              <dd className="apl-mono">{data.latestPackage.unity || '2022.3'}</dd>
            </div>
            <div className="apl-kv-row">
              <dt>{copy.author}</dt>
              <dd>
                {data.author ||
                  data.latestPackage.author?.name ||
                  'HhotateA, GeoXTen Mod'}
              </dd>
            </div>
          </dl>

          {data.latestPackage.vpmDependencies &&
            Object.keys(data.latestPackage.vpmDependencies).length > 0 && (
              <div className="apl-deps-block">
                <h3 className="apl-subhead">{copy.dependencies}</h3>
                <ul className="apl-dep-list">
                  {Object.entries(data.latestPackage.vpmDependencies).map(
                    ([depName, depVer]) => (
                      <li key={depName} className="apl-dep-item">
                        <span className="apl-mono">{depName}</span>
                        <span className="apl-mono apl-dep-ver">{depVer}</span>
                      </li>
                    ),
                  )}
                </ul>
              </div>
            )}

          <div className="apl-disclosure">
            <button
              type="button"
              className="apl-disclosure-trigger"
              aria-expanded={detailsOpen}
              onClick={() => setDetailsOpen((prev) => !prev)}
            >
              <span>{copy.technicalDetails}</span>
              <ChevronDownIcon
                className={`apl-chevron ${detailsOpen ? 'is-open' : ''}`}
              />
            </button>

            {detailsOpen && (
              <div className="apl-disclosure-content">
                {data.latestPackage.zipSHA256 && (
                  <div className="apl-sha-block">
                    <div className="apl-sha-head">
                      <span className="apl-sha-label">{copy.shaLabel}</span>
                      <CopyButton
                        value={data.latestPackage.zipSHA256}
                        label={copy.copySha}
                        copiedLabel={copiedLabel}
                      />
                    </div>
                    <code className="apl-sha-value">
                      {data.latestPackage.zipSHA256}
                    </code>
                  </div>
                )}

                <div className="apl-manifest-links">
                  {data.latestPackage.url && (
                    <a
                      href={data.latestPackage.url}
                      className="apl-btn-secondary apl-btn-compact"
                      download
                    >
                      <DownloadIcon className="apl-btn-icon" />
                      <span>{copy.directZip}</span>
                    </a>
                  )}
                  <a
                    href={LINKS.listingUrl}
                    target="_blank"
                    rel="noopener noreferrer"
                    className="apl-text-link"
                  >
                    {copy.rawJson}
                  </a>
                </div>
              </div>
            )}
          </div>
        </div>
      )}
    </aside>
  );
}
