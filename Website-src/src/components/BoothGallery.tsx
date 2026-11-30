import { useCallback, useEffect, useRef, useState } from 'react';
import { LINKS, type SiteCopy } from '../data/siteData';
import { PauseIcon, PlayIcon } from './Icons';

interface BoothItem {
  title: string;
  url: string;
  thumbnail: string;
}

interface BoothGalleryProps {
  copy: SiteCopy['gallery'];
}

function selectGalleryItems(raw: BoothItem[]): BoothItem[] {
  const unique = new Map<string, BoothItem>();
  for (const item of raw) {
    if (item && item.url && item.thumbnail && !unique.has(item.url)) {
      unique.set(item.url, item);
    }
  }
  const pool = Array.from(unique.values());
  for (let i = pool.length - 1; i > 0; i -= 1) {
    const j = Math.floor(Math.random() * (i + 1));
    [pool[i], pool[j]] = [pool[j], pool[i]];
  }
  return pool.slice(0, 15);
}

/**
 * Preserves HhotateA's original BOOTH compatible products horizontal reel,
 * upgraded with accessible Pause/Play control (R-39), prefers-reduced-motion
 * respect, real hover/focus pause, fixed 140x140 geometry (zero CLS, R-40),
 * and explicit loading/fallback/error states (R-27).
 */
export function BoothGallery({ copy }: BoothGalleryProps) {
  const [items, setItems] = useState<BoothItem[]>([]);
  const [status, setStatus] = useState<'loading' | 'ready' | 'error'>('loading');
  const [usedFallback, setUsedFallback] = useState(false);
  const [userPaused, setUserPaused] = useState(() => {
    if (typeof window === 'undefined' || !window.matchMedia) return false;
    return window.matchMedia('(prefers-reduced-motion: reduce)').matches;
  });

  const hoveredRef = useRef(false);
  const focusedRef = useRef(false);
  const pausedRef = useRef(userPaused);
  const scrollerRef = useRef<HTMLDivElement | null>(null);
  const trackRef = useRef<HTMLDivElement | null>(null);
  const scrollPosRef = useRef(0);

  useEffect(() => {
    pausedRef.current = userPaused;
  }, [userPaused]);

  const loadItems = useCallback(async () => {
    setStatus('loading');
    setUsedFallback(false);
    try {
      const res = await fetch(LINKS.boothGasEndpoint);
      if (!res.ok) throw new Error(`HTTP ${res.status}`);
      const json = (await res.json()) as BoothItem[];
      const picked = selectGalleryItems(json);
      if (picked.length === 0) throw new Error('Empty catalog');
      setItems(picked);
      setStatus('ready');
      return;
    } catch {
      // Fallback cleanly to local snapshot shipped with APL
      try {
        const localRes = await fetch('./products.json');
        if (!localRes.ok) throw new Error(`HTTP ${localRes.status}`);
        const localJson = (await localRes.json()) as BoothItem[];
        const picked = selectGalleryItems(localJson);
        if (picked.length === 0) throw new Error('Empty local snapshot');
        setItems(picked);
        setUsedFallback(true);
        setStatus('ready');
      } catch {
        setStatus('error');
      }
    }
  }, []);

  useEffect(() => {
    void loadItems();
  }, [loadItems]);

  useEffect(() => {
    if (status !== 'ready' || items.length === 0) return;
    const scroller = scrollerRef.current;
    const track = trackRef.current;
    if (!scroller || !track) return;

    let rafId = 0;
    const tick = () => {
      if (!pausedRef.current && !hoveredRef.current && !focusedRef.current) {
        const halfWidth = track.scrollWidth / 2;
        if (halfWidth > 0) {
          scrollPosRef.current += 0.45;
          if (scrollPosRef.current >= halfWidth) {
            scrollPosRef.current -= halfWidth;
          }
          scroller.scrollLeft = scrollPosRef.current;
        }
      } else {
        scrollPosRef.current = scroller.scrollLeft;
      }
      rafId = window.requestAnimationFrame(tick);
    };

    rafId = window.requestAnimationFrame(tick);
    return () => window.cancelAnimationFrame(rafId);
  }, [status, items]);

  const repeatedItems = items.length > 0 ? [...items, ...items] : [];

  return (
    <section id="gallery" className="apl-section apl-gallery-section">
      <div className="apl-container">
        <div className="apl-gallery-bar">
          <div>
            <h2 className="apl-section-title">{copy.heading}</h2>
            <p className="apl-section-lead">{copy.lead}</p>
          </div>
          <div className="apl-gallery-controls">
            <button
              type="button"
              className="apl-btn-secondary apl-btn-compact"
              aria-pressed={userPaused}
              onClick={() => setUserPaused((p) => !p)}
              disabled={status !== 'ready'}
            >
              {userPaused ? (
                <>
                  <PlayIcon className="apl-btn-icon" />
                  <span>{copy.play}</span>
                </>
              ) : (
                <>
                  <PauseIcon className="apl-btn-icon" />
                  <span>{copy.pause}</span>
                </>
              )}
            </button>
          </div>
        </div>

        {status === 'loading' && (
          <div
            className="apl-gallery-skeletons"
            role="status"
            aria-label={copy.loading}
          >
            {Array.from({ length: 7 }).map((_, i) => (
              <div key={i} className="apl-gallery-skeleton-tile" />
            ))}
          </div>
        )}

        {status === 'error' && (
          <div className="apl-panel apl-gallery-error" role="alert">
            <p>{copy.error}</p>
            <button
              type="button"
              onClick={() => void loadItems()}
              className="apl-btn-secondary apl-btn-compact"
            >
              {copy.retry}
            </button>
          </div>
        )}

        {status === 'ready' && (
          <>
            <div
              ref={scrollerRef}
              className="apl-gallery-viewport"
              onMouseEnter={() => {
                hoveredRef.current = true;
              }}
              onMouseLeave={() => {
                hoveredRef.current = false;
              }}
              onFocus={() => {
                focusedRef.current = true;
              }}
              onBlur={() => {
                focusedRef.current = false;
              }}
            >
              <div ref={trackRef} className="apl-gallery-track">
                {repeatedItems.map((item, idx) => {
                  const isDuplicate = idx >= items.length;
                  return (
                    <a
                      key={`${item.url}-${idx}`}
                      href={item.url}
                      target="_blank"
                      rel="noopener noreferrer"
                      className="apl-gallery-card"
                      title={item.title}
                      tabIndex={isDuplicate ? -1 : 0}
                      aria-hidden={isDuplicate ? 'true' : undefined}
                    >
                      <img
                        src={item.thumbnail}
                        alt={isDuplicate ? '' : item.title}
                        width={140}
                        height={140}
                        loading="lazy"
                        decoding="async"
                      />
                    </a>
                  );
                })}
              </div>
            </div>

            {usedFallback && (
              <p className="apl-gallery-note">{copy.fallbackNote}</p>
            )}
          </>
        )}

        <div className="apl-gallery-footer">
          <a
            href={LINKS.boothFormUrl}
            target="_blank"
            rel="noopener noreferrer"
            className="apl-text-link"
          >
            {copy.registerForm}
          </a>
        </div>
      </div>
    </section>
  );
}
