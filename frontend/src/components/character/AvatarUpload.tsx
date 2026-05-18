import { useRef, useState } from 'react';
import { fileToBase64 } from '../../services/files';

interface AvatarUploadProps {
  value: string;
  onChange: (dataUrl: string) => void;
}

export default function AvatarUpload({ value, onChange }: AvatarUploadProps) {
  const inputRef = useRef<HTMLInputElement>(null);
  const [localPreview, setLocalPreview] = useState<string | null>(null);

  async function handleFile(e: React.ChangeEvent<HTMLInputElement>) {
    const file = e.target.files?.[0];
    if (!file) return;
    const dataUrl = await fileToBase64(file);
    setLocalPreview(dataUrl);
    onChange(dataUrl);
  }

  function handleRemove() {
    onChange('');
    setLocalPreview(null);
    if (inputRef.current) inputRef.current.value = '';
  }

  const displaySrc = localPreview || value;

  return (
    <div className="avatar-upload">
      {displaySrc && (
        <div className="avatar-upload-preview">
          <img src={displaySrc.startsWith('data:') || displaySrc.startsWith('http') ? displaySrc : `http://localhost:19784${displaySrc}`} alt="Avatar" />
          <button className="avatar-upload-remove" onClick={handleRemove} title="Remove">X</button>
        </div>
      )}
      <label className="avatar-upload-btn">
        <input ref={inputRef} type="file" accept="image/*" onChange={handleFile} hidden />
        <span className="char-btn">{value ? 'Change' : 'Upload'} Image</span>
      </label>
    </div>
  );
}
