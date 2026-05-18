import { useRef, useEffect, useCallback } from 'react';

interface PropertyMenuProps {
  x: number;
  y: number;
  attrName: string;
  displayName: string;
  isGraphParameter: boolean;
  onToggleGraphParameter: (attrName: string) => void;
  onClose: () => void;
}

export default function PropertyMenu({
  x,
  y,
  attrName,
  displayName,
  isGraphParameter,
  onToggleGraphParameter,
  onClose,
}: PropertyMenuProps) {
  const menuRef = useRef<HTMLDivElement>(null);

  useEffect(() => {
    const handleClickOutside = (e: MouseEvent) => {
      if (menuRef.current && !menuRef.current.contains(e.target as Node)) {
        onClose();
      }
    };
    document.addEventListener('mousedown', handleClickOutside);
    return () => document.removeEventListener('mousedown', handleClickOutside);
  }, [onClose]);

  const handleKeyDown = useCallback((e: React.KeyboardEvent) => {
    if (e.key === 'Escape') onClose();
  }, [onClose]);

  return (
    <div
      ref={menuRef}
      className="graph-context-menu"
      style={{ left: x, top: y }}
      onKeyDown={handleKeyDown}
    >
      <div className="graph-context-menu-header">{displayName}</div>
      <div className="graph-context-menu-list">
        <div
          className={`graph-context-menu-item ${isGraphParameter ? 'graph-context-menu-item-active' : ''}`}
          onClick={() => {
            onToggleGraphParameter(attrName);
            onClose();
          }}
        >
          <div className="graph-context-menu-item-name">
            {isGraphParameter ? 'Remove Graph Parameter' : 'As Graph Parameter'}
          </div>
        </div>

      </div>
    </div>
  );
}
