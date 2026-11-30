import { useCallback, useEffect, useRef, useState } from 'react';
import { CheckIcon, CopyIcon } from './Icons';

interface CopyButtonProps {
  value: string;
  label: string;
  copiedLabel: string;
  showText?: boolean;
  className?: string;
}

/**
 * Tactile copy-to-clipboard button adapted from 21st.dev agent-elements
 * doc-code-copy pattern: smooth icon crossfade/scale transition + aria-live.
 */
export function CopyButton({
  value,
  label,
  copiedLabel,
  showText = false,
  className = '',
}: CopyButtonProps) {
  const [copied, setCopied] = useState(false);
  const timerRef = useRef<number | null>(null);

  useEffect(() => {
    return () => {
      if (timerRef.current !== null) {
        window.clearTimeout(timerRef.current);
      }
    };
  }, []);

  const handleCopy = useCallback(async () => {
    try {
      if (navigator.clipboard && window.isSecureContext) {
        await navigator.clipboard.writeText(value);
      } else {
        const ta = document.createElement('textarea');
        ta.value = value;
        ta.style.position = 'fixed';
        ta.style.opacity = '0';
        document.body.appendChild(ta);
        ta.focus();
        ta.select();
        document.execCommand('copy');
        document.body.removeChild(ta);
      }
      setCopied(true);
      if (timerRef.current !== null) {
        window.clearTimeout(timerRef.current);
      }
      timerRef.current = window.setTimeout(() => setCopied(false), 1800);
    } catch {
      // Fallback: prompt selection if clipboard API is denied
      window.prompt(label, value);
    }
  }, [value, label]);

  return (
    <button
      type="button"
      onClick={handleCopy}
      aria-label={copied ? copiedLabel : label}
      data-copied={copied ? 'true' : 'false'}
      className={`apl-copy-btn ${className}`.trim()}
    >
      <span className="apl-copy-icon-stack">
        <CopyIcon className="apl-copy-glyph apl-copy-glyph-default" />
        <CheckIcon className="apl-copy-glyph apl-copy-glyph-check" />
      </span>
      {showText && (
        <span className="apl-copy-btn-text" aria-live="polite">
          {copied ? copiedLabel : label}
        </span>
      )}
    </button>
  );
}
