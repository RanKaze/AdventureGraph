import { selectFolder } from '../../services/files';

interface FolderSelectorProps {
  value: string;
  onChange: (path: string) => void;
  label?: string;
  placeholder?: string;
}

export default function FolderSelector({ value, onChange, label, placeholder }: FolderSelectorProps) {
  async function handleBrowse() {
    const path = await selectFolder();
    if (path) onChange(path);
  }

  function handleClear() {
    onChange('');
  }

  return (
    <div className="project-settings-section">
      {label && <h3>{label}</h3>}
      <div className="folder-row">
        <input
          type="text"
          value={value}
          readOnly
          placeholder={placeholder || 'Select a folder...'}
        />
        <button className="folder-picker-btn" onClick={handleBrowse}>
          Browse
        </button>
        {value && (
          <button className="folder-picker-btn" onClick={handleClear} title="Clear">
            X          </button>
        )}
      </div>
    </div>
  );
}
