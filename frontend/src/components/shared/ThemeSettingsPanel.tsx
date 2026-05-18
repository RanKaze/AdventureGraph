import { useState, useRef, useEffect, useCallback } from 'react';
import type { ThemeConfig } from '../../themes';
import { BUILT_IN_THEMES, exportThemeJSON, importThemeJSON } from '../../themes';
import { InputText } from './InputText';

interface ThemeSettingsPanelProps {
  open: boolean;
  theme: ThemeConfig;
  onApply: (t: ThemeConfig) => void;
  onClose: () => void;
}

export default function ThemeSettingsPanel({ open, onApply, onClose }: ThemeSettingsPanelProps) {
  const [editTheme, setEditTheme] = useState<ThemeConfig>(JSON.parse(JSON.stringify(BUILT_IN_THEMES[0])));
  const [selectedPreset, setSelectedPreset] = useState('');
  const fileInputRef = useRef<HTMLInputElement>(null);

  useEffect(() => {
    if (!open) return;
    const stored = localStorage.getItem('AdventureGraph-theme');
    if (stored) {
      try {
        const t = JSON.parse(stored) as ThemeConfig;
        if (t?.bg) { setEditTheme(t); return; }
      } catch {}
    }
    setEditTheme(JSON.parse(JSON.stringify(BUILT_IN_THEMES[0])));
  }, [open]);

  const handlePresetSelect = useCallback((presetName: string) => {
    setSelectedPreset(presetName);
    const found = BUILT_IN_THEMES.find(t => t.name === presetName);
    if (found) setEditTheme(JSON.parse(JSON.stringify(found)));
  }, []);

  const handleColorChange = (key: keyof ThemeConfig, value: string) => {
    setEditTheme(prev => ({ ...prev, [key]: value }));
  };

  const handleImport = useCallback(() => {
    fileInputRef.current?.click();
  }, []);

  const handleFileChange = useCallback(async (e: React.ChangeEvent<HTMLInputElement>) => {
    const file = e.target.files?.[0];
    if (!file) return;
    try {
      const text = await file.text();
      const imported = importThemeJSON(text);
      if (imported) {
        setEditTheme(imported);
        setSelectedPreset('');
      } else {
        alert('Invalid theme file');
      }
    } catch {
      alert('Failed to read file');
    }
    e.target.value = '';
  }, []);

  const handleExport = useCallback(() => {
    const json = exportThemeJSON(editTheme);
    const blob = new Blob([json], { type: 'application/json' });
    const url = URL.createObjectURL(blob);
    const a = document.createElement('a');
    a.href = url;
    a.download = `theme-${editTheme.name.replace(/\s+/g, '-').toLowerCase()}.json`;
    a.click();
    URL.revokeObjectURL(url);
  }, [editTheme]);

  const handleApply = useCallback(() => {
    onApply(editTheme);
  }, [editTheme, onApply]);

  if (!open) return null;

  const colorKeys: (keyof ThemeConfig)[] = ['bg', 'surface', 'border', 'text', 'textMuted', 'textSecondary', 'primary', 'danger', 'userMsg'];

  return (
    <div className="modal-overlay" onClick={onClose}>
      <div className="modal-content theme-settings-panel" onClick={e => e.stopPropagation()}>
        <div className="modal-header">
          <h3>Theme Settings</h3>
          <button className="modal-close-btn" onClick={onClose}>×</button>
        </div>

        <div className="theme-settings-body">
          {/* Preset selector */}
          <div className="theme-field-group">
            <label className="theme-field-label">Preset</label>
            <select
              className="theme-select"
              value={selectedPreset || (BUILT_IN_THEMES.find(t =>
                t.bg === editTheme.bg && t.surface === editTheme.surface
              )?.name || '')}
              onChange={e => handlePresetSelect(e.target.value)}
            >
              <option value="">— Custom —</option>
              {BUILT_IN_THEMES.map(t => (
                <option key={t.name} value={t.name}>{t.name}</option>
              ))}
            </select>
          </div>

          {/* Preview */}
          <div className="theme-preview-box">
            <div className="theme-preview-row">
              <span className="theme-preview-label">Preview</span>
              <span className="theme-preview-name">{editTheme.name || 'Custom'}</span>
            </div>
            <div className="theme-preview-swatches">
              <span className="theme-swatch" style={{ background: editTheme.bg }} title="bg" />
              <span className="theme-swatch" style={{ background: editTheme.surface, border: '1px solid var(--border)' }} title="surface" />
              <span className="theme-swatch" style={{ background: editTheme.primary }} title="primary" />
              <span className="theme-swatch" style={{ background: editTheme.text }} title="text" />
              <span className="theme-swatch" style={{ background: editTheme.textMuted }} title="text-muted" />
              <span className="theme-swatch" style={{ background: editTheme.danger }} title="danger" />
            </div>
          </div>

          {/* Color editors */}
          <div className="theme-color-grid">
            {colorKeys.map(key => (
              <div key={key} className="theme-color-field">
                <label className="theme-color-label">{key}</label>
                <div className="theme-color-input-row">
                  <input
                    type="color"
                    className="theme-color-picker"
                    value={editTheme[key]}
                    onChange={e => handleColorChange(key, e.target.value)}
                  />
                  <InputText
                    type="text"
                    className="theme-color-text"
                    value={editTheme[key]}
                    onChange={v => handleColorChange(key, v)}
                  />
                </div>
              </div>
            ))}
          </div>

          {/* Import / Export */}
          <div className="theme-actions">
            <button className="char-btn" onClick={handleImport}>Import JSON</button>
            <button className="char-btn" onClick={handleExport}>Export JSON</button>
          </div>
          <input ref={fileInputRef} type="file" accept=".json" style={{ display: 'none' }} onChange={handleFileChange} />

          {/* Apply */}
          <div className="theme-apply-row">
            <button className="char-btn char-btn-add" onClick={handleApply} style={{ flex: 1 }}>
              Apply Theme
            </button>
          </div>
        </div>
      </div>
    </div>
  );
}
