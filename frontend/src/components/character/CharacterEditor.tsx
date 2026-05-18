import { useState, useRef, useCallback } from 'react';
import type { Character, ProjectSettings } from '../../types';
import AvatarUpload from './AvatarUpload';
import ModelSettingPanel from '../shared/ModelSettingPanel';
import FolderSelector from './FolderSelector';
import SidebarModulePanel from '../shared/SidebarModulePanel';
import { InputText, InputTextarea } from '../shared/InputText';
import * as API from '../../services/character';

interface CharacterEditorProps {
  character: Character;
  settings: ProjectSettings;
  characters: Character[];
  onSave: (settings: ProjectSettings) => void;
  onCharactersChange: (characters: Character[]) => void;
}

export default function CharacterEditor({ character, characters, onCharactersChange }: CharacterEditorProps) {
  const [name, setName] = useState(character.name);
  const [prompt, setPrompt] = useState(character.prompt);
  const [systemPrompt, setSystemPrompt] = useState(character.systemPrompt || '');
  const [imageBase64, setImageBase64] = useState(character.imageBase64);
  const [folder, setFolder] = useState(character.folder || '');
  const [apiUrl, setApiUrl] = useState(character.apiUrl || '');
  const [apiKey, setApiKey] = useState(character.apiKey || '');
  const [apiModel, setApiModel] = useState(character.apiModel || '');
  const [modelSettings, setModelSettings] = useState({
    temperature: character.temperature ?? 0.7,
    maxTokens: character.maxTokens ?? 4096,
    topP: character.topP ?? 1,
    showThinking: character.showThinking ?? false,
    thinkingEffort: 'medium' as 'low' | 'medium' | 'high',
  });

  const debounceRef = useRef<ReturnType<typeof setTimeout> | undefined>(undefined);
  const latestRef = useRef({ name, prompt, systemPrompt, imageBase64, folder, apiUrl, apiKey, apiModel, modelSettings });
  latestRef.current = { name, prompt, systemPrompt, imageBase64, folder, apiUrl, apiKey, apiModel, modelSettings };

  const doSave = useCallback(async () => {
    const s = latestRef.current;
    const result = await API.updateGlobalCharacter(character.id, {
      ...character,
      name: s.name, prompt: s.prompt, systemPrompt: s.systemPrompt,
      imageBase64: s.imageBase64, folder: s.folder,
      apiUrl: s.apiUrl, apiKey: s.apiKey, apiModel: s.apiModel,
      showThinking: s.modelSettings.showThinking,
      temperature: s.modelSettings.temperature,
      maxTokens: s.modelSettings.maxTokens,
      topP: s.modelSettings.topP,
    });
    if (result) onCharactersChange(characters.map(c => c.id === character.id ? result : c));
  }, [character, characters, onCharactersChange]);

  const scheduleSave = useCallback(() => {
    if (debounceRef.current) clearTimeout(debounceRef.current);
    debounceRef.current = setTimeout(doSave, 500);
  }, [doSave]);

  return (
    <SidebarModulePanel title="Character Settings">
      <div className="character-editor">
        <div className="project-settings-section">
          <label>
            Name
            <InputText type="text" value={name} onChange={v => { setName(v); scheduleSave(); }} />
          </label>
          <label>
            Prompt
            <InputTextarea value={prompt} onChange={v => { setPrompt(v); scheduleSave(); }} rows={6} />
          </label>
          <label>
            System Prompt
            <InputTextarea value={systemPrompt} onChange={v => { setSystemPrompt(v); scheduleSave(); }} rows={3} placeholder="Override project system prompt for this character..." />
          </label>
          <label>Avatar</label>
          <AvatarUpload value={imageBase64} onChange={v => { setImageBase64(v); scheduleSave(); }} />
        </div>

        <FolderSelector value={folder} onChange={(path) => { setFolder(path); scheduleSave(); }} label="Character Folder" placeholder="Select a character folder..." />

        <div className="character-edit-section-divider">API Configuration</div>
        <div className="project-settings-section">
          <label>
            API URL
            <InputText type="text" value={apiUrl} onChange={v => { setApiUrl(v); scheduleSave(); }} placeholder="https://api.openai.com/v1" />
          </label>
          <label>
            API Key
            <InputText type="password" value={apiKey} onChange={v => { setApiKey(v); scheduleSave(); }} placeholder="sk-..." />
          </label>
          <label>
            API Model
            <InputText type="text" value={apiModel} onChange={v => { setApiModel(v); scheduleSave(); }} placeholder="gpt-4o" />
          </label>
        </div>

        <ModelSettingPanel settings={modelSettings} onChange={(ms) => { setModelSettings(ms); scheduleSave(); }} />
      </div>
    </SidebarModulePanel>
  );
}
