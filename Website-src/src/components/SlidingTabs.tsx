import {
  useCallback,
  useEffect,
  useId,
  useLayoutEffect,
  useRef,
  useState,
  type KeyboardEvent,
  type ReactNode,
} from 'react';

export interface TabItem<T extends string> {
  id: T;
  label: string;
  content: ReactNode;
}

interface SlidingTabsProps<T extends string> {
  items: TabItem<T>[];
  ariaLabel: string;
  defaultValue?: T;
}

/**
 * Accessible animated sliding-indicator tabs adapted from 21st.dev
 * preview-code-tabs pattern, with ResizeObserver layout sync and roving
 * ArrowLeft / ArrowRight / Home / End keyboard support.
 */
export function SlidingTabs<T extends string>({
  items,
  ariaLabel,
  defaultValue,
}: SlidingTabsProps<T>) {
  const [activeId, setActiveId] = useState<T>(defaultValue ?? items[0].id);
  const baseId = useId();
  const listRef = useRef<HTMLDivElement | null>(null);
  const buttonRefs = useRef<Record<string, HTMLButtonElement | null>>({});
  const [indicator, setIndicator] = useState({ left: 0, width: 0, ready: false });

  const measureIndicator = useCallback(() => {
    const listEl = listRef.current;
    const activeBtn = buttonRefs.current[activeId];
    if (!listEl || !activeBtn) return;

    const listRect = listEl.getBoundingClientRect();
    const btnRect = activeBtn.getBoundingClientRect();
    setIndicator({
      left: btnRect.left - listRect.left,
      width: btnRect.width,
      ready: true,
    });
  }, [activeId]);

  useLayoutEffect(() => {
    measureIndicator();
  }, [measureIndicator, items]);

  useEffect(() => {
    const listEl = listRef.current;
    if (!listEl || typeof ResizeObserver === 'undefined') return;
    const ro = new ResizeObserver(() => measureIndicator());
    ro.observe(listEl);
    return () => ro.disconnect();
  }, [measureIndicator]);

  const handleKeyDown = (event: KeyboardEvent<HTMLButtonElement>, index: number) => {
    let nextIndex = index;
    if (event.key === 'ArrowRight') {
      nextIndex = (index + 1) % items.length;
    } else if (event.key === 'ArrowLeft') {
      nextIndex = (index - 1 + items.length) % items.length;
    } else if (event.key === 'Home') {
      nextIndex = 0;
    } else if (event.key === 'End') {
      nextIndex = items.length - 1;
    } else {
      return;
    }
    event.preventDefault();
    const nextItem = items[nextIndex];
    setActiveId(nextItem.id);
    buttonRefs.current[nextItem.id]?.focus();
  };

  const activeItem = items.find((item) => item.id === activeId) ?? items[0];

  return (
    <div className="apl-tabs">
      <div
        ref={listRef}
        role="tablist"
        aria-label={ariaLabel}
        className="apl-tablist"
      >
        <span
          aria-hidden="true"
          className="apl-tab-indicator"
          style={{
            width: `${indicator.width}px`,
            transform: `translateX(${indicator.left}px)`,
            opacity: indicator.ready ? 1 : 0,
          }}
        />
        {items.map((item, idx) => {
          const isSelected = item.id === activeId;
          const tabId = `${baseId}-tab-${item.id}`;
          const panelId = `${baseId}-panel-${item.id}`;
          return (
            <button
              key={item.id}
              ref={(el) => {
                buttonRefs.current[item.id] = el;
              }}
              id={tabId}
              type="button"
              role="tab"
              aria-selected={isSelected}
              aria-controls={panelId}
              tabIndex={isSelected ? 0 : -1}
              onClick={() => setActiveId(item.id)}
              onKeyDown={(e) => handleKeyDown(e, idx)}
              className="apl-tab-trigger"
              data-active={isSelected ? 'true' : 'false'}
            >
              {item.label}
            </button>
          );
        })}
      </div>

      <div
        id={`${baseId}-panel-${activeItem.id}`}
        role="tabpanel"
        aria-labelledby={`${baseId}-tab-${activeItem.id}`}
        tabIndex={0}
        className="apl-tabpanel"
      >
        {activeItem.content}
      </div>
    </div>
  );
}
