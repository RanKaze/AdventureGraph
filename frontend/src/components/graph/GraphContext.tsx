import { createContext, useContext } from 'react';
import type { Node, Edge } from '@xyflow/react';
import type { GraphNodeData } from './types';

interface GraphContextValue {
  onNodeContextMenu?: (e: React.MouseEvent, nodeId: string) => void;
  onPropertyContextMenu?: (e: React.MouseEvent, nodeId: string, attrName: string) => void;
  updateNodeProperty?: (nodeId: string, attrName: string, value: any) => void;
  nodes?: Node<GraphNodeData>[];
  edges?: Edge[];
}

export const GraphContext = createContext<GraphContextValue>({});

export function useGraphContext() {
  return useContext(GraphContext);
}
