import { useCallback } from 'react';
import { Handle, Position } from '@xyflow/react';
import type { PropertyAttribute } from '../types';
import { getPortColor } from '../types';
import PropertyDrawer from '../../shared/PropertyDrawer';
import type { Character } from '../../../types';

interface PropertyRowProps {
  attr: PropertyAttribute;
  value: any;
  isGraphParameter: boolean;
  isInput?: boolean;
  onChange: (val: any) => void;
  onContextMenu: (e: React.MouseEvent) => void;
  characters?: Character[];
  nodeId?: string;
}

export default function PropertyRow({
  attr,
  value,
  isGraphParameter,
  isInput,
  onChange,
  onContextMenu,
  characters,
  nodeId,
}: PropertyRowProps) {
  const handleContextMenu = useCallback((e: React.MouseEvent) => {
    e.preventDefault();
    e.stopPropagation();
    onContextMenu(e);
  }, [onContextMenu]);

  const color = getPortColor(attr.type);

  return (
    <div
      className={`graph-node-prop ${isGraphParameter ? 'graph-node-prop-param' : ''} ${isInput ? 'graph-node-prop-input' : ''}`}
      onContextMenu={handleContextMenu}
      style={{ position: 'relative' }}
    >
      <Handle
        type="target"
        position={Position.Left}
        id={`__prop_${attr.name}`}
        title={`${attr.displayName}: ${attr.type}`}
        style={{
          position: 'absolute',
          left: 0,
          top: '50%',
          transform: 'translate(-50%, -50%)',
          background: color,
          borderRadius: '50%',
          width: '6px',
          height: '6px',
          border: `2px solid var(--surface)`,
          boxShadow: '0 0 4px rgba(0, 0, 0, 0.4)',
          zIndex: 10,
          opacity: isInput ? 1 : 0.4,
        }}
      />
      <span className="graph-node-prop-label" style={{ marginLeft: '8px' }}>{attr.displayName}</span>
      {isInput ? (
        <span className="graph-node-prop-connected">connected</span>
      ) : (
        <PropertyDrawer
          type={attr.type}
          value={value}
          onChange={onChange}
          className="graph-node-input graph-node-textarea nodrag"
          characters={characters}
          isEnum={attr.isEnum}
          enumValues={attr.enumValues}
          isEnumerableString={attr.isEnumerableString}
          fields={attr.fields}
          nodeId={nodeId}
        />
      )}

    </div>
  );
}
