import { useCallback, useMemo } from 'react';
import type { ProjectSettings, Character, ProjectData } from '../../types';
import { getRootNodeId } from '../../types/character';
import ProjectSettingsPanel from '../project/ProjectSettingsPanel';
import CharacterSettingsPanel from '../character/CharacterSettingsPanel';
import CharacterEditor from '../character/CharacterEditor';
import TreeCanvas from './TreeCanvas';
import SelectAddDelete from './SelectAddDelete';
import GraphParameterPanel from '../graph/GraphParameterPanel';
import type { GraphParameter } from '../graph/GraphParameterPanel';
import { FolderIcon, GraphIcon, PersonIcon, CloseIcon } from './Icons';

interface RightSidebarProps {
  show: boolean;
  settings: ProjectSettings;
  characters: Character[];
  currentProject?: string;
  projectNames: string[];
  projectData: ProjectData | null;
  contextMode: 'project' | 'character' | 'graph';
  character?: Character | null;
  graphNames: string[];
  currentGraph: string | null;
  graphParameters?: GraphParameter[];
  onGraphParameterChange?: (nodeId: string, attrName: string, value: any) => void;
  onGraphParameterReorder?: (orderedIds: string[]) => void;
  onSaveSettings: (settings: ProjectSettings) => void;
  onCharactersChange: (characters: Character[]) => void;
  onClose: () => void;
  onEnterCharacterContext?: (char: Character) => void;
  onGraphChange: (name: string) => void;
  onOpenNewGraph: () => void;
  onOpenDeleteGraphConfirm: () => void;
  onProjectChange: (name: string) => void;
  onOpenNewProject: () => void;
  onOpenDeleteConfirm: () => void;
  onBackToProject?: () => void;
  onActiveNodeChange: (nodeId: string) => void;
  onDeleteNode: (nodeId: string) => void;
  onSelectCharacterNode?: (nodeId: string) => void;
  onDeleteCharacterNode?: (nodeId: string) => void;
}

export default function RightSidebar({
  show,
  settings,
  characters,
  currentProject,
  projectNames,
  projectData,
  contextMode,
  character,
  graphNames,
  currentGraph,
  graphParameters,
  onGraphParameterChange,
  onGraphParameterReorder,
  onSaveSettings,
  onCharactersChange,
  onClose,
  onEnterCharacterContext,
  onGraphChange,
  onOpenNewGraph,
  onOpenDeleteGraphConfirm,
  onProjectChange,
  onOpenNewProject,
  onOpenDeleteConfirm,
  onBackToProject: _onBackToProject,
  onActiveNodeChange,
  onDeleteNode,
  onSelectCharacterNode,
  onDeleteCharacterNode,
}: RightSidebarProps) {
  const characterRootId = useMemo(() => {
    if (!character?.nodes) return '';
    return Object.values(character.nodes).find(n => !n.parentId)?.id || '';
  }, [character?.nodes]);

  const handleDeleteClick = useCallback(() => {
    onOpenDeleteConfirm();
  }, [onOpenDeleteConfirm]);

  const handleGraphDelete = useCallback(() => {
    onOpenDeleteGraphConfirm();
  }, [onOpenDeleteGraphConfirm]);

  const handleGraphCreate = useCallback(() => {
    onOpenNewGraph();
  }, [onOpenNewGraph]);

  return (
    <div className={'right-sidebar' + (show ? ' visible' : '')}>
      <div className="right-sidebar-header">
        <h2>Workspace</h2>
        <button className="sidebar-btn" onClick={onClose} title="Close">
          <CloseIcon size={16} />
        </button>
      </div>
      <div className="right-sidebar-body">
        {/* Project Module — only in project mode */}
        {contextMode === 'project' && (
        <div className="sidebar-module">
          <div className="sidebar-module-header">
            <span className="sidebar-module-icon"><FolderIcon size={14} /></span>
            <span>Project</span>
            <span className="sidebar-module-badge">active</span>
          </div>
          <div className="sidebar-module-body">
            <SelectAddDelete
              options={projectNames}
              value={currentProject || ""}
              onChange={onProjectChange}
              onAdd={onOpenNewProject}
              onDelete={handleDeleteClick}
              placeholder="No projects"
              addTitle="New Project"
              deleteTitle="Delete Project"
              disabled={projectNames.length === 0}
              showDelete={!!currentProject}
              showNoneOption={true}
              itemType="project"
              modalTitle="Delete Project"
            />

            {currentProject && projectData && (
              <div className="sidebar-module-tree">
                <TreeCanvas
                  nodes={projectData.nodes}
                  rootId={projectData.rootId}
                  activeId={projectData.projectActiveNodeId}
                  headerText="Conversations"
                  onSelectNode={onActiveNodeChange}
                  onDeleteNode={onDeleteNode}
                />
              </div>
            )}

            {currentProject && (
              <ProjectSettingsPanel
                settings={settings}
                graphNames={graphNames}
                onSave={onSaveSettings}
                characters={characters}
              />
            )}

          </div>
        </div>
        )}

        {/* Graph Module — only in graph mode */}
        {contextMode === 'graph' && (
        <div className="sidebar-module">
          <div className="sidebar-module-header">
            <span className="sidebar-module-icon"><GraphIcon size={14} /></span>
            <span>Graph</span>
            <span className="sidebar-module-badge">active</span>
          </div>
          <div className="sidebar-module-body">
            <SelectAddDelete
              options={graphNames}
              value={currentGraph || ""}
              onChange={onGraphChange}
              onAdd={handleGraphCreate}
              onDelete={handleGraphDelete}
              placeholder="No graphs"
              addTitle="Create Graph"
              deleteTitle="Delete Graph"
              disabled={graphNames.length === 0}
              showDelete={!!currentGraph}
              showNoneOption={true}
              itemType="graph"
              modalTitle="Delete Graph"
            />
            {currentGraph && graphParameters && (
              <GraphParameterPanel
                parameters={graphParameters}
                onChange={onGraphParameterChange}
                onReorder={onGraphParameterReorder}
              />
            )}
          </div>
        </div>
        )}

        {/* Character Module — only in character mode */}
        {contextMode === 'character' && (
        <div className="sidebar-module">
          <div className="sidebar-module-header">
            <span className="sidebar-module-icon"><PersonIcon size={14} /></span>
            <span>Character</span>
            <span className="sidebar-module-badge">active</span>
          </div>
          <div className="sidebar-module-body">
            {character ? (
              <>
                {characterRootId && (
                  <div className="sidebar-module-tree">
                    <TreeCanvas
                      nodes={character.nodes ?? {}}
                      rootId={characterRootId}
                      activeId={getRootNodeId(character) || ''}
                      headerText="Memories"
                      onSelectNode={onSelectCharacterNode || (() => {})}
                      onDeleteNode={onDeleteCharacterNode || (() => {})}
                    />
                  </div>
                )}
                <CharacterEditor
                character={character}
                settings={settings}
                characters={characters}
                onSave={onSaveSettings}
                onCharactersChange={onCharactersChange}
              />
            </>
            ) : (
              <CharacterSettingsPanel
                settings={settings}
                characters={characters}
                onSave={onSaveSettings}
                onCharactersChange={onCharactersChange}
                onEnterCharacterContext={onEnterCharacterContext}
              />
            )}
          </div>
        </div>
        )}
      </div>
    </div>
  );
}
