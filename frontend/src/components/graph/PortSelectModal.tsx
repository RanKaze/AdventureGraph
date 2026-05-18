import type { PortInfo } from './types';

interface PortSelectModalProps {
  nodeTypeName: string;
  compatiblePorts: PortInfo[];
  onSelect: (port: PortInfo) => void;
  onCancel: () => void;
}

export default function PortSelectModal({ nodeTypeName, compatiblePorts, onSelect, onCancel }: PortSelectModalProps) {
  return (
    <div className="modal-overlay" onClick={onCancel}>
      <div className="modal-content port-select-modal" onClick={e => e.stopPropagation()}>
        <div className="modal-header">
          <h3>Select Port for {nodeTypeName}</h3>
        </div>
        <div className="port-select-body">
          <p className="port-select-hint">Choose a target port for the connection:</p>
          {compatiblePorts.length === 0 && (
            <div className="port-select-empty">No compatible ports found</div>
          )}
          {compatiblePorts.map(port => (
            <div
              key={port.name}
              className="port-select-item"
              onClick={() => onSelect(port)}
            >
              <div className="port-select-item-name">{port.displayName}</div>
              <div className="port-select-item-type">
                :{port.portType?.replace('System.', '')} ({port.type === 'in' ? '→ in' : '← out'})
              </div>
            </div>
          ))}
        </div>
        <div className="port-select-actions">
          <button className="char-btn" onClick={onCancel}>Cancel</button>
        </div>
      </div>
    </div>
  );
}
