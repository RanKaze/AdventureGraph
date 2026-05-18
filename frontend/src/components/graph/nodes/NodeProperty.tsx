import type { PropertyAttribute } from '../types';
import PropertyDrawer from '../../shared/PropertyDrawer';

interface NodePropertyProps {
  attr: PropertyAttribute;
  value: any;
  allProps: Record<string, any>;
  onChange: (val: any) => void;
  onContextMenu?: (e: React.MouseEvent) => void;
  isGraphParameter?: boolean;
  characters?: any[];
  nodeId?: string;
}

export default function NodeProperty({
  attr,
  value,
  allProps: _allProps,
  onChange,
  onContextMenu,
  isGraphParameter,
  characters,
  nodeId,
}: NodePropertyProps) {
  return (
    <div
      className={`graph-node-prop ${isGraphParameter ? 'graph-node-prop-parameter' : ''}`}
      onContextMenu={onContextMenu}
    >
      <span className="graph-node-prop-label">{attr.displayName}</span>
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

    </div>
  );
}
