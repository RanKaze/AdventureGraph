import { useRef, useEffect, useCallback } from 'react';

interface NodeMenuProps {
  x: number;
  y: number;
  nodeId: string;
  nodeTitle: string;
  isFixed?: boolean;
  onDelete: (nodeId: string) => void;
  onClose: () => void;
}

export default function NodeMenu({ x, y, nodeId, nodeTitle, isFixed, onDelete, onClose }: NodeMenuProps) {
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
      <div className="graph-context-menu-header">{nodeTitle}</div>
      <div className="graph-context-menu-list">
        {!isFixed && (
          <div
            className="graph-context-menu-item graph-context-menu-item-danger"
            onClick={() => {
              onDelete(nodeId);
              onClose();
            }}
          >
            <div className="graph-context-menu-item-name">Delete Node</div>
          </div>
        )}
      </div>
    </div>
  );
}
