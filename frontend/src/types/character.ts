import type { Message } from './common';

export interface Character {
  id: string;
  name: string;
  prompt: string;
  systemPrompt: string;
  imageBase64: string;
  folder: string;
  initialized: boolean;
  temperature?: number;
  maxTokens?: number;
  topP?: number;
  showThinking?: boolean;
  thinkingEffort?: 'low' | 'medium' | 'high';
  apiUrl?: string;
  apiKey?: string;
  apiModel?: string;
  characterActiveNodeId?: string;
  nodes?: Record<string, CharacterNode>;
}

export function getRootNodeId(character: Character): string | null {
  if (!character.nodes) return null;
  const nodes = Object.values(character.nodes);
  const root = nodes.find(n => !n.parentId);
  return root?.id || null;
}

export interface CharacterNode {
  id: string;
  parentId?: string;
  userMessage?: string;
  messages: Message[];
  label?: string;
  createdAt?: number;
}
