import Modal from './Modal';

interface DebugModalProps {
  open: boolean;
  onClose: () => void;
  info: string;
  nodeId?: string;
  nodeType?: string;
  targetJson?: string;
}

function highlightJson(json: string): string {
  return json.replace(
    /("(?:[^"\\]|\\.)*")\s*:/g,
    '<span class="json-key">$1</span>:'
  ).replace(
    /(^|\s|[:,[])\s*("(?:[^"\\]|\\.)*")/g,
    '$1<span class="json-string">$2</span>'
  ).replace(
    /(^|\s|[:,[])\s*(-?\d+(?:\.\d+)?(?:[eE][+-]?\d+)?)/g,
    '$1<span class="json-number">$2</span>'
  ).replace(
    /(^|\s|[:,[])\s*(\b(?:true|false)\b)/g,
    '$1<span class="json-bool">$2</span>'
  ).replace(
    /(^|\s|[:,[])\s*(\bnull\b)/g,
    '$1<span class="json-null">$2</span>'
  );
}

export default function DebugModal({ open, onClose, info, nodeId, nodeType, targetJson }: DebugModalProps) {
  return (
    <Modal open={open} onClose={onClose} title="Debug">
      <div className="debug-modal">
        <div className="debug-modal-meta">
          {nodeType && <span className="debug-modal-type">{nodeType}</span>}
          {nodeId && <span className="debug-modal-id">{nodeId}</span>}
        </div>
        {targetJson ? (
          <div className="debug-modal-content" style={{ maxHeight: '60vh', overflow: 'auto' }}>
            <pre
              style={{ whiteSpace: 'pre-wrap', wordBreak: 'break-word' }}
              dangerouslySetInnerHTML={{ __html: highlightJson(targetJson) }}
            />
          </div>
        ) : (
          <div className="debug-modal-content">
            <pre>{info}</pre>
          </div>
        )}
        <div className="modal-actions">
          <button onClick={onClose} className="btn-primary">OK</button>
        </div>
      </div>
    </Modal>
  );
}
