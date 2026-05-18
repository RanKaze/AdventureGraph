import type { Message, Modify, Character } from '../../types';
import EditableMessage from './EditableMessage';
import Bubble from './Bubble';

interface ChatDisplayProps {
  messages: Message[];
  streamingContent?: string;
  streamingReasoning?: string;
  aiName: string;
  streamingName?: string;
  characters: Character[];
  conversationFold?: boolean;
  writeFileFoldRegex?: string;
  pendingOptions: { question: string; options: string[] } | null;
  onOptionSelect: (value: string) => void;
  onRollback?: (messageId: string, modify: Modify) => void;
  onSaveVersion?: (messageId: string, newContent: string) => void;
}

export default function ChatDisplay({
  messages,
  streamingContent,
  streamingReasoning,
  aiName,
  streamingName,
  characters,
  conversationFold,
  writeFileFoldRegex,
  pendingOptions,
  onOptionSelect,
  onRollback,
  onSaveVersion,
}: ChatDisplayProps) {
  const hasContent = messages.length > 0 || (streamingContent && streamingContent.length > 0) || (streamingReasoning && streamingReasoning.length > 0);

  if (!hasContent) {
    return (
      <div className="chat-display empty">
        <p>Start a conversation by typing a message below.</p>
      </div>
    );
  }

  const displayAiName = aiName || 'AI';

  function getNameForMsg(msg: Message): string | undefined {
    if (msg.role !== 'assistant') return undefined;
    if (msg.characterId) {
      const char = characters.find(c => c.id === msg.characterId);
      if (char) return char.name;
    }
    return displayAiName;
  }

  return (
    <div className="chat-display">
      {messages.map((msg, index) => (
        <EditableMessage
          key={msg.id || `msg-${index}`}
          message={msg}
          messageId={msg.id || `msg-${index}`}
          aiName={getNameForMsg(msg)}
          conversationFold={conversationFold}
          writeFileFoldRegex={writeFileFoldRegex}
          onRollback={onRollback}
          onSaveVersion={onSaveVersion}
        />
      ))}
      {streamingContent || streamingReasoning ? (
        <Bubble variant="streaming" name={streamingName || displayAiName}>
          {streamingReasoning && (
            <div className="reasoning-content">{streamingReasoning}</div>
          )}
          {streamingContent && (
            <div className="message-content">
              {streamingContent}
              <span className="streaming-cursor" />
            </div>
          )}
        </Bubble>
      ) : null}
      {pendingOptions && (
        <div className="options-panel">
          <div className="options-question">{pendingOptions.question}</div>
          <div className="options-list">
            {pendingOptions.options.map((opt, i) => (
              <button key={i} className="option-btn" onClick={() => onOptionSelect(opt)}>
                {opt}
              </button>
            ))}
          </div>
        </div>
      )}
    </div>
  );
}