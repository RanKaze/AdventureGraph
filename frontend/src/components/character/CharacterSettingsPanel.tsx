import { useState, useMemo, useCallback } from 'react';
import type { Character, ProjectSettings } from '../../types';
import SelectAddDelete from '../shared/SelectAddDelete';
import SidebarModulePanel from '../shared/SidebarModulePanel';
import NewProjectModal from '../project/NewProjectModal';
import CharacterEditModal from './CharacterEditModal';
import { InputText } from '../shared/InputText';
import * as API from '../../services/character';

interface CharacterSettingsPanelProps {
  settings: ProjectSettings;
  characters: Character[];
  onSave: (settings: ProjectSettings) => void;
  onCharactersChange: (characters: Character[]) => void;
  onEnterCharacterContext?: (char: Character) => void;
}

export default function CharacterSettingsPanel({ settings: _settings, characters, onSave: _onSave, onCharactersChange, onEnterCharacterContext }: CharacterSettingsPanelProps) {
  const [newName, setNewName] = useState('');
  const [editingChar, setEditingChar] = useState<Character | null>(null);
  const [creating, setCreating] = useState(false);
  const [newSetModalOpen, setNewSetModalOpen] = useState(false);
  const [customSets, setCustomSets] = useState<string[]>([]);
  const [activeCharacterId, setActiveCharacterId] = useState('');

  const activeId = activeCharacterId;

  const characterSets = useMemo(() => {
    const sets = new Map<string, Character[]>();
    characters.forEach(char => {
      const folder = char.folder || 'Default';
      if (!sets.has(folder)) sets.set(folder, []);
      sets.get(folder)!.push(char);
    });
    return sets;
  }, [characters]);

  const setNames = useMemo(() => {
    const fromChars = Array.from(characterSets.keys());
    const merged = new Set([...fromChars, ...customSets]);
    return Array.from(merged);
  }, [characterSets, customSets]);

  const [currentSet, setCurrentSet] = useState('');

  const effectiveSet = setNames.includes(currentSet) ? currentSet : '';

  const displayedCharacters = useMemo(() => {
    return characterSets.get(effectiveSet) || [];
  }, [characterSets, effectiveSet]);

  const handleOpenNewSetModal = useCallback(() => {
    setNewSetModalOpen(true);
  }, []);

  const handleCreateSet = useCallback((name: string) => {
    if (!setNames.includes(name)) {
      setCustomSets(prev => [...prev, name]);
    }
    setCurrentSet(name);
    setNewSetModalOpen(false);
  }, [setNames]);

  const handleDeleteSet = useCallback(async () => {
    const charsToDelete = characterSets.get(effectiveSet) || [];
    for (const char of charsToDelete) {
      await API.deleteGlobalCharacter(char.id);
    }
    setCustomSets(prev => prev.filter(s => s !== effectiveSet));
    const remainingChars = characters.filter(c => (c.folder || 'Default') !== effectiveSet);
    onCharactersChange(remainingChars);
    const deletedIds = new Set(charsToDelete.map(c => c.id));
    if (deletedIds.has(activeId)) setActiveCharacterId('');
    const remainingSets = setNames.filter(s => s !== effectiveSet);
    setCurrentSet(remainingSets.length > 0 ? remainingSets[0] : '');
  }, [characterSets, effectiveSet, characters, activeId, onCharactersChange, setNames]);

  const handleCreate = useCallback(async () => {
    if (!newName.trim() || creating) return;
    setCreating(true);
    try {
      const result = await API.createGlobalCharacter({
        name: newName.trim(),
        prompt: '', systemPrompt: '', imageBase64: '',
        folder: effectiveSet,
        showThinking: false, temperature: 0.7, maxTokens: 4096, topP: 1,
        apiUrl: '', apiKey: '', apiModel: '',
      } as any);
      if (result) {
        onCharactersChange([...characters, result]);
        setNewName('');
      }
    } catch (err) {
      console.error('Failed to create character:', err);
    } finally {
      setCreating(false);
    }
  }, [newName, creating, effectiveSet, characters, onCharactersChange]);

  const handleEditSave = useCallback(async (updated: Character) => {
    const result = await API.updateGlobalCharacter(updated.id, updated);
    if (result) {
      onCharactersChange(characters.map(c => c.id === updated.id ? result : c));
    }
  }, [characters, onCharactersChange]);

  async function deleteChar(id: string) {
    await API.deleteGlobalCharacter(id);
    if (activeId === id) setActiveCharacterId('');
    onCharactersChange(characters.filter(c => c.id !== id));
  }

  function selectChar(char: Character) {
    setActiveCharacterId(activeId === char.id ? '' : char.id);
  }

  return (
    <div className="character-settings-panel">
      <div className="character-settings-section">
        <SelectAddDelete
          options={setNames}
          value={effectiveSet}
          onChange={setCurrentSet}
          onAdd={handleOpenNewSetModal}
          onDelete={handleDeleteSet}
          placeholder="No sets"
          addTitle="New Set"
          deleteTitle="Delete Set"
          showDelete={setNames.length > 0}
          showNoneOption={true}
          itemType="character set"
          modalTitle="Delete Character Set"
        />
      </div>

      {effectiveSet && (
        <SidebarModulePanel title="Characters">
          <div className="character-settings-body">
            <div className="character-settings-create">
              <InputText
                className="character-settings-input"
                placeholder="New character name..."
                value={newName}
                onChange={setNewName}
                onKeyDown={e => { if (e.key === 'Enter' && !(e.nativeEvent as KeyboardEvent).isComposing) handleCreate(); }}
              />
              <button className="char-btn char-btn-add" onClick={handleCreate} disabled={creating || !newName.trim()}>
                Create
              </button>
            </div>

            <div className="character-settings-list">
              {displayedCharacters.length === 0 && (
                <div className="character-settings-empty">No characters yet. Create one above.</div>
              )}
              {displayedCharacters.map(char => (
                <div key={char.id} className={`character-settings-item${activeId === char.id ? ' active' : ''}`}>
                  <div className="character-settings-item-main" onClick={() => selectChar(char)} onDoubleClick={() => onEnterCharacterContext?.(char)}>
                    {char.imageBase64 && (
                      <img
                        src={char.imageBase64.startsWith('data:') || char.imageBase64.startsWith('http') ? char.imageBase64 : `http://localhost:19784${char.imageBase64}`}
                        alt=""
                        className="character-settings-avatar"
                      />
                    )}
                    <div className="character-settings-item-info">
                      <span className="character-settings-item-name">{char.name}</span>
                    </div>
                  </div>
                  <div className="character-settings-item-actions">
                    <button className="char-btn" onClick={(e) => { e.stopPropagation(); setEditingChar(char); }}>Edit</button>
                    <button className="char-btn char-btn-danger" onClick={(e) => { e.stopPropagation(); deleteChar(char.id); }}>Delete</button>
                  </div>
                </div>
              ))}
            </div>
          </div>
        </SidebarModulePanel>
      )}

      {editingChar && (
        <CharacterEditModal
          key={editingChar.id}
          open={true}
          char={editingChar}
          onClose={() => setEditingChar(null)}
          onSave={handleEditSave}
        />
      )}

      <NewProjectModal
        open={newSetModalOpen}
        onClose={() => setNewSetModalOpen(false)}
        onSubmit={handleCreateSet}
        existingNames={setNames}
        title="Create New Character Set"
      />
    </div>
  );
}
