import type { Message } from './common';
import type { ProjectSettings } from './common';

export interface BubbleItem {
  id: string;
  name: string;
  role: string;
  content: string;
  createdAt?: number;
}

export interface TreeNode {
  id: string;
  parentId?: string;
  userMessage?: string;
  messages: Message[];
  bubbles?: BubbleItem[];
  label?: string;
  createdAt?: number;
}

export interface ProjectData {
  rootId: string;
  projectActiveNodeId: string;
  project_settings?: ProjectSettings;
  nodes: Record<string, TreeNode>;
}
