import { useState, useEffect } from 'react';
import type { ITreeNode } from '../shared/TreeCanvas';
import TreeCanvas from '../shared/TreeCanvas';

interface AnchorSelectorPanelProps {
  open: boolean;
  nodes: Record<string, ITreeNode>;
  rootId: string;
  currentAnchorNodeId?: string;
  characterName: string;
  onSelect: (nodeId: string) => void;
  onClose: () => void;
}

export default function AnchorSelectorPanel({ open, nodes, rootId, currentAnchorNodeId, characterName, onSelect, onClose }: AnchorSelectorPanelProps) {
  const [selectedId, setSelectedId] = useState<string | null>(currentAnchorNodeId || null);

  useEffect(() => {
    if (open) {
      setSelectedId(currentAnchorNodeId || null);
    }
  }, [open, currentAnchorNodeId]);

  if (!open || !rootId) return null;

  return (
    <div className="modal-overlay" onClick={onClose}>
      <div className="modal-content anchor-selector-panel" onClick={e => e.stopPropagation()}>
        <div className="modal-header">
          <h3>Select Anchor Node</h3>
        </div>
        <div className="anchor-selector-body">
          <p className="anchor-selector-hint">
            Choose a memory node for <strong>{characterName}</strong> as the anchor point. New conversations will develop from this node.
          </p>
          <TreeCanvas
            nodes={nodes}
            rootId={rootId}
            activeId={selectedId || ''}
            headerText={`${characterName} Memories`}
            onSelectNode={(id) => setSelectedId(id)}
          />
        </div>
        <div className="anchor-selector-actions">
          <button
            className="char-btn char-btn-primary"
            disabled={!selectedId}
            onClick={() => { if (selectedId) onSelect(selectedId); }}
          >
            Select
          </button>
          <button className="char-btn" onClick={onClose}>Cancel</button>
        </div>
      </div>
    </div>
  );
}
