import type { SiteCopy } from '../data/siteData';

interface ModShowcaseProps {
  freezeCopy: SiteCopy['freezeSection'];
  modCopy: SiteCopy['modSection'];
  coreCopy: SiteCopy['coreSection'];
}

export function ModShowcase({
  freezeCopy,
  modCopy,
  coreCopy,
}: ModShowcaseProps) {
  return (
    <section id="changes" className="apl-section">
      <div className="apl-container">
        <div className="apl-freeze-block">
          <div className="apl-section-header">
            <h2 className="apl-section-title">{freezeCopy.heading}</h2>
            <p className="apl-section-lead">{freezeCopy.lead}</p>
          </div>

          <div className="apl-freeze-layout">
            <div className="apl-table-wrap">
              <table className="apl-spec-table">
                <thead>
                  <tr>
                    <th scope="col">{freezeCopy.tableHeaders.feature}</th>
                    <th scope="col">{freezeCopy.tableHeaders.cost}</th>
                    <th scope="col">{freezeCopy.tableHeaders.behavior}</th>
                  </tr>
                </thead>
                <tbody>
                  {freezeCopy.rows.map((row) => (
                    <tr key={row.feature}>
                      <th scope="row" className="apl-spec-row-head">
                        {row.feature}
                      </th>
                      <td className="apl-spec-cost apl-mono">{row.cost}</td>
                      <td className="apl-spec-behavior">{row.behavior}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>

            <div className="apl-menu-strip">
              <div className="apl-menu-strip-head">
                <h3 className="apl-menu-strip-title">
                  {freezeCopy.menuHeading}
                </h3>
                <p className="apl-menu-strip-note">{freezeCopy.menuNote}</p>
              </div>

              <ul className="apl-vrc-menu-list">
                {freezeCopy.icons.map((icon) => (
                  <li key={icon.src} className="apl-vrc-menu-item">
                    <span className="apl-vrc-medallion">
                      <img
                        src={icon.src}
                        alt={icon.label}
                        width={64}
                        height={64}
                        loading="lazy"
                        decoding="async"
                      />
                    </span>
                    <span className="apl-vrc-menu-label">{icon.label}</span>
                    <span className="apl-vrc-menu-note">{icon.note}</span>
                  </li>
                ))}
              </ul>
            </div>
          </div>
        </div>

        <div className="apl-changes-block">
          <div className="apl-section-header">
            <h2 className="apl-section-title">{modCopy.heading}</h2>
            <p className="apl-section-lead">{modCopy.lead}</p>
          </div>

          <div className="apl-change-grid">
            {modCopy.items.map((item) => (
              <article key={item.id} className="apl-change-entry">
                <div className="apl-change-head">
                  <h3 className="apl-change-title">{item.title}</h3>
                  <span className="apl-cost-tag apl-mono">{item.costTag}</span>
                </div>
                <p className="apl-change-summary">{item.summary}</p>
                <p className="apl-change-detail">{item.detail}</p>
                <p className="apl-change-files">
                  <span className="apl-change-files-label">
                    {modCopy.filesLabel}:
                  </span>{' '}
                  <code className="apl-mono">{item.files}</code>
                </p>
              </article>
            ))}
          </div>
        </div>

        <div className="apl-core-block">
          <div className="apl-section-header apl-core-header">
            <h2 className="apl-section-title">{coreCopy.heading}</h2>
            <p className="apl-section-lead">{coreCopy.lead}</p>
          </div>

          <dl className="apl-core-grid">
            {coreCopy.items.map((cap) => (
              <div key={cap.title} className="apl-core-item">
                <dt>{cap.title}</dt>
                <dd>{cap.description}</dd>
              </div>
            ))}
          </dl>
        </div>
      </div>
    </section>
  );
}
