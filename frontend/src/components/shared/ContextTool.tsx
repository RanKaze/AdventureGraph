import { SaveIcon } from './Icons';

interface ContextToolProps {
  contextMode: 'project' | 'character' | 'graph';
  graphDirty?: boolean;
  onGraphSave?: () => void;
  graphSaveStatus?: 'idle' | 'saving' | 'saved' | 'error';
}

export default function ContextTool({
  contextMode,
  graphDirty,
  onGraphSave,
  graphSaveStatus = 'idle',
}: ContextToolProps) {
  if (contextMode !== 'graph') {
    return null;
  }

  const saveBtnText = graphSaveStatus === 'saving' ? 'Saving...'
    : graphSaveStatus === 'saved' ? 'Saved'
    : graphSaveStatus === 'error' ? 'Failed'
    : 'Save';

  return (
    <div className="context-tool">
      <button
        className={'context-tool-btn' + (graphSaveStatus === 'error' ? ' context-tool-btn-error' : '') + (graphDirty ? ' context-tool-btn-dirty' : '')}
        onClick={onGraphSave}
        disabled={graphSaveStatus === 'saving'}
        title={graphDirty ? 'Unsaved changes' : 'Save graph'}
      >
        <SaveIcon size={14} />
        <span>{saveBtnText}</span>
      </button>
    </div>
  );
}
