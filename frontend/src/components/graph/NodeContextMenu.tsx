import { useState, useCallback, useRef, useEffect } from 'react';
import type { NodeTypeInfo } from './types';
import { InputText } from '../shared/InputText';

interface NodeContextMenuProps {
  x: number;
  y: number;
  nodeTypes: NodeTypeInfo[];
  filterPortType?: string;
  onSelect: (typeName: string) => void;
  onClose: () => void;
}

export default function NodeContextMenu({ x, y, nodeTypes, filterPortType, onSelect, onClose }: NodeContextMenuProps) {
  const [search, setSearch] = useState('');
  const inputRef = useRef<HTMLInputElement>(null);
  const menuRef = useRef<HTMLDivElement>(null);

  useEffect(() => {
    inputRef.current?.focus();
    const handleClickOutside = (e: MouseEvent) => {
      if (menuRef.current && !menuRef.current.contains(e.target as Node)) {
        onClose();
      }
    };
    document.addEventListener('mousedown', handleClickOutside);
    return () => document.removeEventListener('mousedown', handleClickOutside);
  }, [onClose]);

  const filtered = nodeTypes
    .filter(t => t.typeName.toLowerCase().includes(search.toLowerCase()))
    .map(t => {
      if (!filterPortType) return { ...t, hasCompatible: true };
      const compatible = t.ports.filter(p => {
        if (p.type === 'in' && filterPortType) return p.portType === filterPortType;
        if (p.type === 'out' && filterPortType) return p.portType === filterPortType;
        return false;
      });
      return { ...t, compatiblePorts: compatible, hasCompatible: compatible.length > 0 };
    })
    .filter(t => t.hasCompatible);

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
      <div className="graph-context-menu-header">
        {filterPortType ? `Create Node (connected: ${filterPortType})` : 'Create Node'}
      </div>
      <InputText
        ref={inputRef}
        className="graph-context-menu-search"
        placeholder="Search nodes..."
        value={search}
        onChange={setSearch}
      />
      <div className="graph-context-menu-list">
        {filtered.length === 0 && (
          <div className="graph-context-menu-empty">No compatible nodes found</div>
        )}
        {filtered.map(nt => (
          <div
            key={nt.typeName}
            className="graph-context-menu-item"
            onClick={() => onSelect(nt.typeName)}
          >
            <div className="graph-context-menu-item-name">{nt.typeName}</div>
          </div>
        ))}
      </div>
    </div>
  );
}
