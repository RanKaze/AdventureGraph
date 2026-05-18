import type { ModelSettings } from '../../types';

interface ModelSettingPanelProps {
  settings: ModelSettings;
  onChange: (settings: ModelSettings) => void;
}

const EFFORT_OPTIONS: { value: ModelSettings['thinkingEffort']; label: string }[] = [
  { value: 'low', label: 'Low' },
  { value: 'medium', label: 'Medium' },
  { value: 'high', label: 'High' },
];

const MODEL_PARAMS: { key: keyof ModelSettings; label: string; min: number; max: number; step: number }[] = [
  { key: 'temperature', label: 'Temperature', min: 0, max: 2, step: 0.01 },
  { key: 'maxTokens', label: 'Max Tokens', min: 1, max: 131072, step: 1 },
  { key: 'topP', label: 'Top P', min: 0, max: 1, step: 0.01 },
];

export default function ModelSettingPanel({ settings, onChange }: ModelSettingPanelProps) {
  return (
    <div className="project-settings-section">
      <h3>Parameters</h3>
      {MODEL_PARAMS.map(({ key, label, min, max, step }) => (
        <label key={key}>
          {label}
          <div className="param-row">
            <input
              type="range"
              min={min}
              max={max}
              step={step}
              value={settings[key] as number}
              onChange={(e) => onChange({ ...settings, [key]: parseFloat(e.target.value) })}
            />
            <input
              type="number"
              min={min}
              max={max}
              step={step}
              value={settings[key] as number}
              onChange={(e) => {
                const v = parseFloat(e.target.value);
                if (!isNaN(v)) onChange({ ...settings, [key]: Math.min(max, Math.max(min, v)) });
              }}
            />
          </div>
        </label>
      ))}

      <h3>Thinking</h3>
      <label className="toggle-label">
        <input
          type="checkbox"
          checked={settings.showThinking}
          onChange={(e) => onChange({ ...settings, showThinking: e.target.checked })}
        />
        <span>Enable reasoning / thinking mode</span>
      </label>
      {settings.showThinking && (
        <label>
          Effort
          <select
            value={settings.thinkingEffort}
            onChange={(e) => onChange({ ...settings, thinkingEffort: e.target.value as ModelSettings['thinkingEffort'] })}
          >
            {EFFORT_OPTIONS.map((opt) => (
              <option key={opt.value} value={opt.value}>{opt.label}</option>
            ))}
          </select>
        </label>
      )}
    </div>
  );
}
