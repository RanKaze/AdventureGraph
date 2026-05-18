﻿﻿﻿﻿import { useState, useCallback, useRef, useEffect } from 'react';
import type { Message, Modify } from '../../types';
import FoldSection from './FoldSection';
import Bubble from './Bubble';

interface EditableMessageProps {
  message: Message;
  messageId: string;
  aiName?: string;
  conversationFold?: boolean;
  writeFileFoldRegex?: string;
  onRollback?: (messageId: string, modify: Modify) => void;
  onSaveVersion?: (messageId: string, newContent: string) => void;
  // eslint-disable-next-line @typescript-eslint/no-unused-vars
  _unused?: boolean;
}

export default function EditableMessage(props: EditableMessageProps) {
  const { message, messageId, aiName, conversationFold, writeFileFoldRegex, onRollback } = props;
  const [showVersionPanel, setShowVersionPanel] = useState(false);
  const panelRef = useRef<HTMLDivElement>(null);

  const blocks = message.blocks || [];
  const hasModifies = blocks.some(b => b.modify !== null);
  const displayText = blocks.length > 0
    ? blocks.map(b => b.modify ? b.modify.content : b.text).join('')
    : message.content;

  const modifies = blocks
    .map(b => b.modify)
    .filter((m): m is NonNullable<typeof m> => m !== null)
    .filter((m, i, arr) => arr.findIndex(x => x.id === m.id) === i);

  function parseFileMessage(): { operation: string; path: string; content: string } | null {
    const m = displayText.match(/^\[(Viewing file:|Writing file:|Listing files:|User selection:)\s*(.*?)\]\n([\s\S]*)$/);
    if (!m) return null;
    return { operation: m[1], path: m[2], content: m[3] };
  }

  const fileInfo = parseFileMessage();

  const hasContent = !!(displayText?.trim() || fileInfo);
  const hasThinking = !!message.reasoning;
  if (!hasContent && !hasThinking) return null;

  useEffect(() => {
    if (!showVersionPanel) return;
    const handleClickOutside = (e: MouseEvent) => {
      if (panelRef.current && !panelRef.current.contains(e.target as Node)) {
        setShowVersionPanel(false);
      }
    };
    document.addEventListener('mousedown', handleClickOutside);
    return () => document.removeEventListener('mousedown', handleClickOutside);
  }, [showVersionPanel]);

  const handleVersionRollback = useCallback((modify: Modify) => {
    onRollback?.(messageId, modify);
    setShowVersionPanel(false);
  }, [messageId, onRollback]);

  const toggleVersionPanel = useCallback((e: React.MouseEvent) => {
    e.stopPropagation();
    setShowVersionPanel(prev => !prev);
  }, []);

  function renderConversationContent() {
    return (
      <div className="message-content">
        {renderBlocks()}
      </div>
    );
  }

  function renderBlocks() {
    if (blocks.length === 0) {
      return <span>{message.content}</span>;
    }

    const elements: React.ReactNode[] = [];
    let key = 0;

    for (const block of blocks) {
      if (!block.modify) {
        elements.push(<span key={'e' + key++}>{block.text}</span>);
      } else if (block.modify.diffType === 'delete') {
        elements.push(
          <span
            key={'d' + key++}
            style={{
              display: 'inline-block',
              width: 1,
              height: '1em',
              backgroundColor: block.modify.color,
              verticalAlign: 'middle',
              cursor: 'pointer',
              userSelect: 'none',
              margin: '0 1px',
            }}
            title="Removed text"
            onClick={() => onRollback?.(messageId, block.modify!)}
          />
        );
      } else {
        elements.push(
          <span
            key={'i' + key++}
            onClick={() => onRollback?.(messageId, block.modify!)}
            style={{ color: block.modify.color, cursor: 'pointer' }}
          >{block.modify.content}</span>
        );
      }
    }

    return elements;
  }

  function renderBody() {
    if (fileInfo) {
      const op = fileInfo.operation;
      if (op === 'Listing files:') {
        let items: string[] = [];
        try { items = JSON.parse(fileInfo.content); } catch { items = [fileInfo.content]; }
        return (
          <FoldSection label={`Listing files: ${fileInfo.path || '(root)'}`} defaultFolded>
            <div className="file-message-content">
              {items.map((item, i) => <div key={i} className="listing-item">{item}</div>)}
            </div>
          </FoldSection>
        );
      }

      if (op === 'User selection:') {
        return (
          <div className="user-selection-message">
            <div className="user-selection-question">{fileInfo.path}</div>
            <div className="user-selection-answer">{fileInfo.content}</div>
          </div>
        );
      }

      const isViewing = op === 'Viewing file:';
      let folded = isViewing;
      if (!isViewing && writeFileFoldRegex) {
        try { folded = new RegExp(writeFileFoldRegex).test(fileInfo.path); } catch {}
      }
      return (
        <FoldSection label={`${isViewing ? 'Viewing' : 'Writing'} file: ${fileInfo.path}`} defaultFolded={folded}>
          <pre className="file-message-content"><code>{fileInfo.content}</code></pre>
        </FoldSection>
      );
    }

    const folded = message.role === 'assistant' && conversationFold;
    const content = folded ? (
      <FoldSection label="Conversation" defaultFolded>
        {renderConversationContent()}
      </FoldSection>
    ) : renderConversationContent();

    return content;
  }

  return (
    <>
      {hasThinking && (
        <Bubble
          variant="assistant"
          name={aiName || 'AI'}
        >
          <div className="reasoning-content">{message.reasoning}</div>
        </Bubble>
      )}
      {hasContent && (
        <Bubble
          variant={message.role as 'user' | 'assistant'}
          name={message.role === 'user' ? 'You' : (aiName || 'AI')}
          extra={hasModifies ? (
            <div className="version-badge-wrapper">
              <span
                className="edit-badge rollback-btn"
                onClick={toggleVersionPanel}
                title="Click to view version history"
              >
                →?{modifies.length} ver{modifies.length > 1 ? 's' : ''}
              </span>
              {showVersionPanel && (
                <div className="version-panel" ref={panelRef}>
                  <div className="version-panel-header">Version History</div>
                  {modifies.map((mod, idx) => {
                    const diffLabel = mod.diffType === 'delete' ? 'Del' : mod.diffType === 'insert' ? 'Add' : 'Rep';
                    const origText = mod.block?.text || '';
                    return (
                      <div key={mod.id} className="version-item">
                        <div className="version-item-info">
                          <span
                            className="version-item-label"
                            style={{ color: mod.color }}
                          >
                            Mod {idx + 1}
                          </span>
                          <span className="version-item-diff-type">{diffLabel}</span>
                          <span className="version-item-orig">"{origText}"</span>
                          <span className="version-item-arrow">→</span>
                          <span className="version-item-content">"{mod.content}"</span>
                        </div>
                        <button
                          className="version-item-rollback"
                          onClick={(e) => {
                            e.stopPropagation();
                            handleVersionRollback(mod);
                          }}
                          title={'Rollback modification ' + (idx + 1)}
                        >
                          Rollback
                        </button>
                      </div>
                    );
                  })}
                </div>
              )}
            </div>
          ) : undefined}
        >
          {renderBody()}
        </Bubble>
      )}
    </>
  );
}
