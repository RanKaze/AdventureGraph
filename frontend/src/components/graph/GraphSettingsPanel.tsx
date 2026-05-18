import { useState, useEffect, useCallback } from 'react';
import { api } from '../../services/api';

interface GraphSettingsPanelProps {
  open: boolean;
  onClose: () => void;
  onOpenGraph: (name: string) => void;
}

export default function GraphSettingsPanel({ open, onClose, onOpenGraph }: GraphSettingsPanelProps) {
  const [graphNames, setGraphNames] = useState<string[]>([]);
  const [newName, setNewName] = useState('');
  const [loading, setLoading] = useState(false);

  const loadGraphs = useCallback(async () => {
    try {
      const names = await api('/api/graphs') as string[];
      if (Array.isArray(names)) setGraphNames(names);
    } catch {}
  }, []);

  useEffect(() => {
    if (open) loadGraphs();
  }, [open, loadGraphs]);

  const handleCreate = useCallback(async () => {
    if (!newName.trim()) return;
    setLoading(true);
    try {
      await api(`/api/graphs/${encodeURIComponent(newName.trim())}`, { method: 'POST' });
      setNewName('');
      await loadGraphs();
    } catch (err) {
      console.error('Failed to create graph:', err);
    } finally {
      setLoading(false);
    }
  }, [newName, loadGraphs]);

  const handleDelete = useCallback(async (name: string) => {
    try {
      await api(`/api/graphs/${encodeURIComponent(name)}`, { method: 'DELETE' });
      await loadGraphs();
    } catch (err) {
      console.error('Failed to delete graph:', err);
    }
  }, [loadGraphs]);

  if (!open) return null;

  return (
    <div className="modal-overlay" onClick={onClose}>
      <div className="modal-content graph-settings-panel" onClick={e => e.stopPropagation()}>
        <div className="modal-header">
          <h3>Graph Editor</h3>
          <button className="modal-close-btn" onClick={onClose}>×</button>
        </div>

        <div className="graph-settings-body">
          <div className="graph-settings-create">
            <input
              className="graph-settings-input"
              placeholder="New graph name..."
              value={newName}
              onChange={e => setNewName(e.target.value)}
              onKeyDown={e => e.key === 'Enter' && handleCreate()}
            />
            <button className="char-btn char-btn-add" onClick={handleCreate} disabled={loading || !newName.trim()}>
              Create
            </button>
          </div>

          <div className="graph-settings-list">
            {graphNames.length === 0 && (
              <div className="graph-settings-empty">No graphs yet. Create one above.</div>
            )}
            {graphNames.map(name => (
              <div key={name} className="graph-settings-item">
                <span className="graph-settings-item-name">{name}</span>
                <div className="graph-settings-item-actions">
                  <button className="char-btn" onClick={() => onOpenGraph(name)}>Open</button>
                  <button className="char-btn char-btn-danger" onClick={() => handleDelete(name)}>Delete</button>
                </div>
              </div>
            ))}
          </div>
        </div>
      </div>
    </div>
  );
}
