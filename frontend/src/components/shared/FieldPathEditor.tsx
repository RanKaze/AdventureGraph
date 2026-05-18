import { useEffect, useMemo, useState } from 'react';
import { useGraphContext } from '../graph/GraphContext';
import Selector from './Selector';
import { InputText } from './InputText';
import { getTypeFields } from '../../services/graph';

interface FieldPathOption {
  path: string;
  displayName: string;
  type: string;
}

export default function FieldPathEditor({
  value,
  onChange,
  nodeId,
}: {
  value: any;
  onChange: (val: any) => void;
  nodeId?: string;
}) {
  const { nodes, edges } = useGraphContext();
  const [options, setOptions] = useState<FieldPathOption[]>([]);
  const [loading, setLoading] = useState(false);

  // Find the connected input type for the In port of this node
  const connectedType = useMemo(() => {
    if (!nodeId || !nodes || !edges) return null;
    const edge = edges.find(
      (e: any) => e.target === nodeId && (e.targetHandle === 'In' || e.targetHandle?.toLowerCase() === 'in')
    );
    if (!edge) return null;
    const sourceNode = nodes.find((n: any) => n.id === edge.source);
    if (!sourceNode) return null;
    const ports = (sourceNode.data as any)?.ports;
    if (!ports) return null;
    const port = ports.find((p: any) => p.name === edge.sourceHandle);
    return port?.portType || null;
  }, [nodeId, nodes, edges]);

  // Fetch field paths from backend
  useEffect(() => {
    if (!connectedType) {
      setOptions([]);
      return;
    }
    setLoading(true);
    getTypeFields(connectedType)
      .then((data) => setOptions(data || []))
      .catch(() => setOptions([]))
      .finally(() => setLoading(false));
  }, [connectedType]);

  const currentPath = value && typeof value === 'object' ? value.path || '' : value || '';

  if (!connectedType) {
    return (
      <div
        style={{
          display: 'flex',
          alignItems: 'center',
          gap: 4,
          fontSize: 11,
          color: 'var(--text-muted)',
          opacity: 0.7,
          whiteSpace: 'nowrap',
          overflow: 'hidden',
          textOverflow: 'ellipsis',
          flex: 1,
          minWidth: 0,
          padding: '3px 6px',
          borderRadius: 6,
          border: '1px dashed var(--border)',
          userSelect: 'none',
        }}
        title="Connect the In port to enable field selection"
      >
        <span style={{ flexShrink: 0, fontSize: 10 }}>⛓️</span>
        <span style={{ overflow: 'hidden', textOverflow: 'ellipsis' }}>Connect In port</span>
      </div>
    );
  }

  const selectorOptions = options.map((o) => ({ value: o.path, label: o.displayName }));

  return (
    <Selector
      options={selectorOptions}
      value={currentPath}
      onChange={(v) => onChange({ path: v })}
      placeholder={loading ? 'Loading...' : 'Select field...'}
      disabled={loading}
      showNoneOption
      noneLabel="[None]"
    />
  );
}
