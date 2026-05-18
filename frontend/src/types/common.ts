export interface ProjectSetting {
  model_config_name: string;
}

export interface ProjectSettings {
  /**
   * Project Graph Runtime System:
   * The name of the graph selected for runtime use in this project.
   * This references a graph definition created in the Graph Authoring System.
   */
  projectGraph?: string;
  /**
   * Project Graph Runtime System:
   * Project-specific parameter value overrides for the selected graph.
   * Key format: "nodeId|attrName". Values override the graph's default parameter values.
   */
  graphParameterValues?: Record<string, any>;
  /**
   * Project Graph Runtime System:
   * Project-specific display name overrides for graph parameters.
   * Key format: "nodeId|attrName".
   */
  graphParameterDisplayNames?: Record<string, string>;
  /**
   * Project Graph Runtime System:
   * Project-specific input height overrides for graph parameters (in pixels).
   * Key format: "nodeId|attrName".
   */
  graphParameterInputHeights?: Record<string, number>;
}

export interface Message {
  id: string;
  role: 'user' | 'assistant';
  content: string;
  reasoning?: string;
  characterId?: string;
  blocks?: StringBlock[];
}

export interface Modify {
  id: string;
  content: string;
  color: string;
  diffType: 'delete' | 'insert' | 'replace';
  block?: { text: string };
}

export interface StringBlock {
  id: string;
  text: string;
  startLine: number;
  endLine: number;
  color: string;
  diffType: 'delete' | 'insert' | 'replace';
  modify?: Modify;
}

export interface ModelSettings {
  temperature: number;
  maxTokens: number;
  topP: number;
  showThinking: boolean;
  thinkingEffort: 'low' | 'medium' | 'high';
}
