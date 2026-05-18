import { useState, useEffect } from "react";
import { InputText } from "./InputText";

interface ApiConfig {
  url: string;
  key: string;
  model: string;
}

interface SettingsPanelProps {
  open: boolean;
  settings: ApiConfig;
  onSave: (settings: ApiConfig) => void;
  onClose: () => void;
  onTestConnection: (settings: ApiConfig) => Promise<boolean>;
}

export default function SettingsPanel({ open, settings, onSave, onClose, onTestConnection }: SettingsPanelProps) {
  const [url, setUrl] = useState(settings.url);
  const [key, setKey] = useState(settings.key);
  const [model, setModel] = useState(settings.model);
  const [testing, setTesting] = useState(false);
  const [testStatus, setTestStatus] = useState<"idle" | "success" | "error">("idle");
  const [testMessage, setTestMessage] = useState("");

  useEffect(() => {
    if (open) {
      setUrl(settings.url);
      setKey(settings.key);
      setModel(settings.model);
      setTestStatus("idle");
      setTestMessage("");
    }
  }, [open, settings]);

  if (!open) return null;

  const handleSaveAndClose = () => {
    onSave({ url, key, model });
    onClose();
  };

  const handleTest = async () => {
    setTesting(true);
    setTestStatus("idle");
    setTestMessage("");
    try {
      const ok = await onTestConnection({ url, key, model });
      if (ok) {
        setTestStatus("success");
        setTestMessage("Connection successful!");
      } else {
        setTestStatus("error");
        setTestMessage("Connection failed: no response");
      }
    } catch (err) {
      setTestStatus("error");
      setTestMessage(`Connection failed: ${err instanceof Error ? err.message : "Unknown error"}`);
    } finally {
      setTesting(false);
    }
  };

  const statusClass = testStatus === "success" ? "status-success" : testStatus === "error" ? "status-error" : "";

  return (
    <div className="settings-overlay" onClick={onClose}>
      <div className="settings-panel" onClick={(e) => e.stopPropagation()}>
        <h2>API Settings</h2>

        <label>
          API URL
          <InputText
            type="text"
            value={url}
            onChange={setUrl}
            placeholder="https://api.openai.com/v1"
          />
        </label>
        <label>
          API Key
          <input
            type="password"
            value={key}
            onChange={(e) => setKey(e.target.value)}
            placeholder="sk-..."
          />
        </label>
        <label>
          Model
          <InputText
            type="text"
            value={model}
            onChange={setModel}
            placeholder="gpt-4o"
          />
        </label>

        {testMessage && (
          <div className={`connection-status ${statusClass}`}>{testMessage}</div>
        )}

        <div className="settings-actions">
          <button onClick={onClose}>Cancel</button>
          <button className="btn-test" onClick={handleTest} disabled={testing || !url || !key || !model}>
            {testing ? "Testing..." : "Test Connection"}
          </button>
          <button onClick={handleSaveAndClose}>Apply</button>
        </div>
      </div>
    </div>
  );
}
