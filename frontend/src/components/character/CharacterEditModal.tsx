import { useState, useEffect } from 'react';
import Modal from '../shared/Modal';
import AvatarUpload from './AvatarUpload';
import ModelSettingPanel from '../shared/ModelSettingPanel';
import FolderSelector from './FolderSelector';
import { InputText, InputTextarea } from '../shared/InputText';
import type { Character } from '../../types';

interface CharacterEditModalProps {
  open: boolean;
  char: Character;
  onClose: () => void;
  onSave: (char: Character) => void;
}

function charToForm(char: Character) {
  return {
    name: char.name,
    prompt: char.prompt || '',
    systemPrompt: char.systemPrompt || '',
    imageBase64: char.imageBase64 || '',
    folder: char.folder || '',
    apiUrl: char.apiUrl || '',
    apiKey: char.apiKey || '',
    apiModel: char.apiModel || '',
    temperature: char.temperature ?? 0.7,
    maxTokens: char.maxTokens ?? 4096,
    topP: char.topP ?? 1,
    showThinking: char.showThinking ?? false,
  };
}

export default function CharacterEditModal({ open, char, onClose, onSave }: CharacterEditModalProps) {
  const [form, setForm] = useState(charToForm(char));

  useEffect(() => {
    if (open) {
      setForm(charToForm(char));
    }
  }, [open, char]);

  function handleSave() {
    if (!form.name.trim()) return;
    onSave({
      ...char,
      name: form.name,
      prompt: form.prompt,
      systemPrompt: form.systemPrompt,
      imageBase64: form.imageBase64,
      folder: form.folder,
      apiUrl: form.apiUrl,
      apiKey: form.apiKey,
      apiModel: form.apiModel,
      temperature: form.temperature,
      maxTokens: form.maxTokens,
      topP: form.topP,
      showThinking: form.showThinking,
    });
    onClose();
  }

  return (
    <Modal open={open} onClose={onClose} title={`Edit ${char.name}`}>
      <div className="character-edit-modal-body">
        <label>
          Name
          <InputText type="text" value={form.name} onChange={v => setForm({ ...form, name: v })} placeholder="Character name..." />
        </label>
        <label>
          Prompt
          <InputTextarea value={form.prompt} onChange={v => setForm({ ...form, prompt: v })} placeholder="You are a helpful assistant that..." rows={4} />
        </label>
        <label>
          System Prompt
          <InputTextarea value={form.systemPrompt} onChange={v => setForm({ ...form, systemPrompt: v })} placeholder="Override project system prompt for this character..." rows={3} />
        </label>
        <label>Avatar</label>
        <AvatarUpload value={form.imageBase64} onChange={v => setForm({ ...form, imageBase64: v })} />
        <FolderSelector value={form.folder} onChange={(path) => setForm({ ...form, folder: path })} label="Character Folder" placeholder="Select a character folder..." />
        <div className="character-edit-section-divider">API Configuration</div>
        <label>
          API URL
          <InputText type="text" value={form.apiUrl} onChange={v => setForm({ ...form, apiUrl: v })} placeholder="https://api.openai.com/v1" />
        </label>
        <label>
          API Key
          <InputText type="password" value={form.apiKey} onChange={v => setForm({ ...form, apiKey: v })} placeholder="sk-..." />
        </label>
        <label>
          API Model
          <InputText type="text" value={form.apiModel} onChange={v => setForm({ ...form, apiModel: v })} placeholder="gpt-4o" />
        </label>
        <ModelSettingPanel
          settings={{
            temperature: form.temperature,
            maxTokens: form.maxTokens,
            topP: form.topP,
            showThinking: form.showThinking,
            thinkingEffort: 'medium',
          }}
          onChange={(ms) => setForm({ ...form, temperature: ms.temperature, maxTokens: ms.maxTokens, topP: ms.topP, showThinking: ms.showThinking })}
        />
        <div className="character-edit-panel-actions">
          <button className="char-btn" onClick={handleSave}>Save</button>
          <button className="char-btn" onClick={onClose}>Cancel</button>
        </div>
      </div>
    </Modal>
  );
}
