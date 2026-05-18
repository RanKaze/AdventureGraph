import { useState, type KeyboardEvent } from "react";
import { InputTextarea } from "../shared/InputText";

interface ChatInputProps {
  onSend: (message: string) => void;
  disabled: boolean;
  loading?: boolean;
  onAbort?: () => void;
}

export default function ChatInput({ onSend, disabled, loading, onAbort }: ChatInputProps) {
  const [input, setInput] = useState("");

  const handleSend = () => {
    const trimmed = input.trim();
    if (!trimmed || disabled) return;
    onSend(trimmed);
    setInput("");
  };

  const handleKeyDown = (e: KeyboardEvent<HTMLTextAreaElement>) => {
    if (e.key === "Enter" && !e.shiftKey && !(e.nativeEvent as globalThis.KeyboardEvent).isComposing) {
      e.preventDefault();
      handleSend();
    }
  };

  return (
    <div className="chat-input">
      <InputTextarea
        value={input}
        onChange={setInput}
        onKeyDown={handleKeyDown}
        placeholder="Type your message..."
        rows={2}
        disabled={disabled || loading}
      />
      {loading ? (
        <button className="stop-btn" onClick={onAbort}>
          ⏹ Stop
        </button>
      ) : (
        <button onClick={handleSend} disabled={disabled || !input.trim()}>
          Send
        </button>
      )}
    </div>
  );
}
