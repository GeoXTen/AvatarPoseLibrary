import { useState } from 'react';
import type { SiteCopy } from '../data/siteData';
import { ChevronDownIcon } from './Icons';

interface ModShowcaseProps {
  modCopy: SiteCopy['modSection'];
  coreCopy: SiteCopy['coreSection'];
}

/**
 * Interactive expandable specification rows for GeoXTen fork changes,
 * paired with a clean hairline-divided spec list for original APL features.
 * Intentionally avoids uniform copy-paste AI feature cards with emoji icons.
 */
export function ModShowcase({ modCopy, coreCopy }: ModShowcaseProps) {
  const [openId, setOpenId] = useState<string>(modCopy.items[0]?.id ?? '');

  return (
    <section id="changes" className="apl-section">
      <div className="apl-container">
        <div className="apl-section-header">
          <h2 className="apl-section-title">{modCopy.heading}</h2>
          <p className="apl-section-lead">{modCopy.lead}</p>
        </div>

        <div className="apl-spec-accordion" role="list">
          {modCopy.items.map((item) => {
            const isOpen = openId === item.id;
            const panelId = `mod-spec-${item.id}`;
            return (
              <div
                key={item.id}
                role="listitem"
                className="apl-spec-row"
                data-open={isOpen ? 'true' : 'false'}
              >
                <button
                  type="button"
                  className="apl-spec-trigger"
                  aria-expanded={isOpen}
                  aria-controls={panelId}
                  onClick={() => setOpenId(isOpen ? '' : item.id)}
                >
                  <span className="apl-spec-index apl-mono">{item.index}</span>
                  <span className="apl-spec-main">
                    <span className="apl-spec-title">{item.title}</span>
                    <span className="apl-spec-summary">{item.summary}</span>
                  </span>
                  <ChevronDownIcon
                    className={`apl-chevron ${isOpen ? 'is-open' : ''}`}
                  />
                </button>

                {isOpen && (
                  <div id={panelId} className="apl-spec-detail">
                    <p>{item.detail}</p>
                    <p className="apl-spec-scope">
                      <span className="apl-spec-scope-label">
                        {modCopy.scopeLabel}:
                      </span>{' '}
                      <code className="apl-mono">{item.scope}</code>
                    </p>
                  </div>
                )}
              </div>
            );
          })}
        </div>

        <div className="apl-core-block">
          <div className="apl-section-header apl-core-header">
            <h2 className="apl-section-title">{coreCopy.heading}</h2>
            <p className="apl-section-lead">{coreCopy.lead}</p>
          </div>

          <div className="apl-core-grid">
            {coreCopy.items.map((cap) => (
              <article key={cap.title} className="apl-core-item">
                <h3>{cap.title}</h3>
                <p>{cap.description}</p>
              </article>
            ))}
          </div>
        </div>
      </div>
    </section>
  );
}
