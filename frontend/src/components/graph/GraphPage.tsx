import { useCallback, useEffect, useMemo, useRef, useState } from 'react';
import {
  ReactFlow,
  Background,
  Controls,
  MiniMap,

  useNodesState,
  useEdgesState,
  BackgroundVariant,
  type Connection,
  type Edge,
  type EdgeChange,
  type Node,
  type NodeChange,
  type ReactFlowInstance,
} from '@xyflow/react';
import '@xyflow/react/dist/style.css';
import GenericNode from './nodes/GenericNode';
import DraggableEdge from './nodes/DraggableEdge';
import GraphMenu from './menus/GraphMenu';
import NodeMenu from './menus/NodeMenu';
import PropertyMenu from './menus/PropertyMenu';
import PortSelectModal from './PortSelectModal';
import { GraphContext } from './GraphContext';
import type { GraphNodeData, NodeTypeInfo, PortInfo, PropertyAttribute } from './types';
import { getPortColor } from './types';
import { getGraph, getGraphNodeTypes, createGraph, saveFullGraph, getTypeCompatibility, computeDynamicPorts } from '../../services/graph';
import type { ThemeConfig } from '../../themes';
import type { GraphParameter } from './GraphParameterPanel';

interface GraphPageProps {
  projectName: string;
  theme: ThemeConfig;
  characters?: any[];
  onDirtyChange?: (dirty: boolean) => void;
  onSaveStatusChange?: (status: 'idle' | 'saving' | 'saved' | 'error') => void;
  onSaveRef?: (saveFn: () => void) => void;
  onGraphParametersChange?: (params: GraphParameter[]) => void;
  onUpdateNodePropertyRef?: (updateFn: (nodeId: string, attrName: string, value: any) => void) => void;
  onUpdateNodePortsRef?: (updateFn: (nodeId: string, dynamicPorts: any[]) => void) => void;
  onPropertyChange?: (nodeId: string, attrName: string, value: any) => void;
  onGraphParameterReorderRef?: (reorderFn: (orderedIds: string[]) => void) => void;
}

const FIXED_NODE_IDS = new Set(['on_execute']);

function dynamicPortsToPortInfo(dynamicPorts: any[]): PortInfo[] {
  return (dynamicPorts || []).map((dp: any) => ({
    name: dp.portName,
    displayName: dp.portName,
    type: (dp.direction === 'input' ? 'in' : 'out') as 'in' | 'out',
    isArray: dp.capacity === 'multi',
    portType: dp.portType || 'string',
    baseTypes: [] as string[],
  }));
}

function mergeDynamicPorts(ports: PortInfo[], oldDynamicNames: string[] | undefined, dynamicPorts: any[]): { ports: PortInfo[]; dynamicNames: string[] } {
  const oldNames = new Set(oldDynamicNames || []);
  const newNames = (dynamicPorts || []).map((dp: any) => dp.portName);
  const staticPorts = ports.filter(p => !oldNames.has(p.name));
  const newDynamicPorts = dynamicPortsToPortInfo(dynamicPorts);
  return {
    ports: [...staticPorts, ...newDynamicPorts],
    dynamicNames: newNames,
  };
}

function isFixedNodeId(id: string): boolean {
  return FIXED_NODE_IDS.has(id);
}

function isTypeCompatible(
  sourceType: string,
  sourceBaseTypes: string[],
  targetType: string,
  targetBaseTypes: string[],
  compatibilityMap: Record<string, string[]>
): boolean {
  if (!sourceType || !targetType) return false;
  const s = sourceType.toLowerCase();
  const t = targetType.toLowerCase();
  if (s === t) return true;
  if (t === 'object') return true;
  const numericTypes = ['int32', 'int64', 'int', 'long', 'single', 'double', 'decimal', 'float'];
  if (numericTypes.includes(s) && numericTypes.includes(t)) return true;
  if (sourceBaseTypes.some(bt => bt.toLowerCase() === t)) return true;
  if (targetBaseTypes.some(bt => bt.toLowerCase() === s)) return true;
  const compatibleTypes = compatibilityMap[sourceType] || [];
  return compatibleTypes.some(ct => ct.toLowerCase() === t);
}

function getEdgePortColors(
  nodes: Node<GraphNodeData>[],
  source: string,
  sourceHandle: string | null | undefined,
  target: string,
  targetHandle: string | null | undefined,
): { sourceColor: string; targetColor: string } {
  const sourceNode = nodes.find(n => n.id === source);
  const targetNode = nodes.find(n => n.id === target);
  const sourceData = sourceNode?.data as GraphNodeData | undefined;
  const targetData = targetNode?.data as GraphNodeData | undefined;

  let sourceColor = '#555';
  let targetColor = '#555';

  if (sourceData && sourceHandle) {
    const port = sourceData.ports?.find(p => p.name === sourceHandle);
    if (port) sourceColor = getPortColor(port.portType);
  }

  if (targetData && targetHandle) {
    if (targetHandle.startsWith('__prop_')) {
      const attrName = targetHandle.replace('__prop_', '');
      const attr = targetData.propertyAttributes?.find(a => a.name === attrName);
      if (attr) targetColor = getPortColor(attr.type);
    } else {
      const port = targetData.ports?.find(p => p.name === targetHandle);
      if (port) targetColor = getPortColor(port.portType);
    }
  }

  return { sourceColor, targetColor };
}

export default function GraphPage({ projectName, theme, characters, onDirtyChange, onSaveStatusChange, onSaveRef, onGraphParametersChange, onUpdateNodePropertyRef, onUpdateNodePortsRef, onPropertyChange, onGraphParameterReorderRef }: GraphPageProps) {
  const reactFlowWrapper = useRef<HTMLDivElement>(null);
  const reactFlowInstance = useRef<ReactFlowInstance<Node<GraphNodeData>, Edge> | null>(null);
  const [nodes, setNodes, onNodesChange] = useNodesState<Node<GraphNodeData>>([]);
  const [edges, setEdges, onEdgesChange] = useEdgesState<Edge>([]);
  const [canvasMenu, setCanvasMenu] = useState<{ x: number; y: number; filterPortType?: string } | null>(null);
  const [nodeMenu, setNodeMenu] = useState<{ x: number; y: number; nodeId: string } | null>(null);
  const [propertyMenu, setPropertyMenu] = useState<{ x: number; y: number; nodeId: string; attrName: string } | null>(null);
  function stripInternalFields<T extends Record<string, any>>(obj: T): any {
  if (Array.isArray(obj)) return obj.map(stripInternalFields);
  if (obj && typeof obj === 'object') {
    const out: Record<string, any> = {};
    for (const key of Object.keys(obj)) {
      if (key === 'measured' || key === 'width' || key === 'height' || key === 'positionAbsolute' || key === 'internals' || key === 'selected' || key === 'dragging' || key === 'zIndex' || key === 'resizing') continue;
      out[key] = stripInternalFields(obj[key]);
    }
    return out;
  }
  return obj;
}

function nodesEdgesEqual(a: Node<GraphNodeData>[], b: Node<GraphNodeData>[], c: Edge[], d: Edge[]) {
  return JSON.stringify(stripInternalFields(a)) === JSON.stringify(stripInternalFields(b))
      && JSON.stringify(stripInternalFields(c)) === JSON.stringify(stripInternalFields(d));
}

const [saveStatus, setSaveStatus] = useState<'idle' | 'saving' | 'saved' | 'error'>('idle');
const [loading, setLoading] = useState(true);
const [nodeTypesList, setNodeTypesList] = useState<NodeTypeInfo[]>([]);
const [portSelect, setPortSelect] = useState<{
    nodeTypeInfo: NodeTypeInfo;
    pendingFrom: { source: string; sourceHandle: string };
    portType: string;
    screenX: number;
    screenY: number;
  } | null>(null);
  const pendingConnectionRef = useRef<{ source: string; sourceHandle: string; screenX: number; screenY: number } | null>(null);
  const reconnectingEdgeRef = useRef<string | null>(null);
  const typeCompatibilityRef = useRef<Record<string, string[]>>({});
  const ctrlPressedRef = useRef(false);

  const nodesRef = useRef(nodes);
  nodesRef.current = nodes;
  const edgesRef = useRef(edges);
  edgesRef.current = edges;

  const initialNodesRef = useRef<Node<GraphNodeData>[]>([]);
  const initialEdgesRef = useRef<Edge[]>([]);
  const graphParameterOrderRef = useRef<string[]>([]);

  useEffect(() => {
    const handleKeyDown = (e: KeyboardEvent) => {
      if (e.key === 'Control') ctrlPressedRef.current = true;
    };
    const handleKeyUp = (e: KeyboardEvent) => {
      if (e.key === 'Control') ctrlPressedRef.current = false;
    };
    window.addEventListener('keydown', handleKeyDown);
    window.addEventListener('keyup', handleKeyUp);
    return () => {
      window.removeEventListener('keydown', handleKeyDown);
      window.removeEventListener('keyup', handleKeyUp);
    };
  }, []);

  const isDirty = useMemo(() => {
    if (loading) return false;
    return !nodesEdgesEqual(nodes, initialNodesRef.current, edges, initialEdgesRef.current);
  }, [nodes, edges, loading]);

  useEffect(() => {
    onDirtyChange?.(isDirty);
  }, [isDirty, onDirtyChange]);

  useEffect(() => {
    getGraphNodeTypes().then((data: any) => {
      if (Array.isArray(data)) {
        setNodeTypesList(data.map((nt: any) => ({
          typeName: nt.typeName,
          displayName: nt.displayName || nt.typeName,
          ports: nt.ports || [],
          propertyAttributes: nt.propertyAttributes || [],
        })));
      }
    }).catch(() => {});
    getTypeCompatibility().then((data: any) => {
      if (data && typeof data === 'object') {
        typeCompatibilityRef.current = data;
      }
    }).catch(() => {});
  }, []);

  useEffect(() => {
    (async () => {
      setLoading(true);
      let loadedNodes: Node<GraphNodeData>[] = [];
      let loadedEdges: Edge[] = [];
      try {
        let data: any = await getGraph(projectName);
        if (!data) {
          await createGraph(projectName);
          data = await getGraph(projectName);
        }
        if (data?.graphParameterOrder && Array.isArray(data.graphParameterOrder)) {
          graphParameterOrderRef.current = data.graphParameterOrder;
        }
        if (data?.graphNodes) {
          loadedNodes = Object.values(data.graphNodes).map((gn: any) => {
            const nodeTypeInfo = nodeTypesList.find(t => t.typeName === gn.type);
            const attr = gn.propertyAttributes && gn.propertyAttributes.length > 0
              ? gn.propertyAttributes
              : (nodeTypeInfo?.propertyAttributes || []);
            const size = gn.width > 0 || gn.height > 0
              ? { width: gn.width || 160, height: gn.height || 80 }
              : { width: 160, height: 80 };
            const isFixedNode = isFixedNodeId(gn.id);
            const merged = mergeDynamicPorts(nodeTypeInfo?.ports || [], [], gn.dynamicPorts);
            return {
              id: gn.id,
              type: gn.type,
              position: { x: gn.x, y: gn.y },
              draggable: true,
              deletable: !isFixedNode,
              style: {
                borderRadius: gn.shape === 'rectangle' ? '8px' : '30px',
                width: size.width,
                height: size.height,
              },
              data: {
                nodeType: gn.type,
                title: gn.title || gn.type,
                shape: gn.shape || 'round',
                size,
                ports: merged.ports,
                _dynamicPortNames: merged.dynamicNames,
                propertyAttributes: attr,
                properties: gn.properties || {},
                isFixed: isFixedNode,
                characters: characters || [],
              },
            };
          });
          if (loadedNodes.length > 0) setNodes(loadedNodes);
        }
        if (data?.graphEdges) {
          loadedEdges = [];
          const nds = loadedNodes.length > 0 ? loadedNodes : nodesRef.current;
          for (const ge of data.graphEdges) {
            const sourceNode = nds.find(n => n.id === (ge.outputPortNodeId || ge.sourceNodeId));
            const targetNode = nds.find(n => n.id === (ge.inputPortNodeId || ge.targetNodeId));
            const sourceData = sourceNode?.data as GraphNodeData | undefined;
            const targetData = targetNode?.data as GraphNodeData | undefined;
            const sourceOutPorts = sourceData?.ports?.filter(p => p.type === 'out') || [];
            const targetInPorts = targetData?.ports?.filter(p => p.type === 'in') || [];
            // Prefer explicit handle names (supports property edges); fall back to index lookup for backward compatibility
            let sourceHandle = ge.sourceHandle || sourceOutPorts[ge.outputPortIndex]?.name || ge.sourcePort || undefined;
            let targetHandle = ge.targetHandle || targetInPorts[ge.inputPortIndex]?.name || ge.targetPort || undefined;
            if (!sourceHandle && sourceOutPorts.length > 0) sourceHandle = sourceOutPorts[0].name;
            if (!targetHandle && targetInPorts.length > 0) targetHandle = targetInPorts[0].name;
            const edgeId = ge.id || `e_${ge.outputPortNodeId || ge.sourceNodeId}_${ge.inputPortNodeId || ge.targetNodeId}_${sourceHandle ?? 'null'}_${targetHandle ?? 'null'}`;
            if (!loadedEdges.find(e => e.id === edgeId)) {
              const { sourceColor, targetColor } = getEdgePortColors(nds, ge.outputPortNodeId || ge.sourceNodeId, sourceHandle, ge.inputPortNodeId || ge.targetNodeId, targetHandle);
              loadedEdges.push({
                id: edgeId,
                source: ge.outputPortNodeId || ge.sourceNodeId,
                sourceHandle,
                target: ge.inputPortNodeId || ge.targetNodeId,
                targetHandle,
                type: 'draggable',
                data: { sourceColor, targetColor },
              });
            }
          }
          if (loadedEdges.length > 0) setEdges(loadedEdges);
        }
      } catch (err) {
        console.error('Failed to load graph:', err);
      } finally {
        initialNodesRef.current = JSON.parse(JSON.stringify(loadedNodes));
        initialEdgesRef.current = JSON.parse(JSON.stringify(loadedEdges));
        setLoading(false);
      }
    })();
  }, [projectName, nodeTypesList, setNodes, setEdges]);

  const graphParameters = useMemo<GraphParameter[]>(() => {
    const params: GraphParameter[] = [];
    for (const node of nodes) {
      const data = node.data as GraphNodeData;
      const props = data.properties || {};
      const attrs = data.propertyAttributes || [];
      for (const attr of attrs) {
        if (props[`__param_${attr.name}`]) {
          params.push({
            nodeId: node.id,
            nodeTitle: data.title || data.nodeType,
            attrName: attr.name,
            displayName: attr.displayName,
            type: attr.type || 'String',
            value: props[attr.name] ?? attr.defaultValue ?? '',
            fields: attr.fields,
          });
        }
      }
    }
    const order = graphParameterOrderRef.current;
    if (order.length > 0) {
      const orderMap = new Map(order.map((key, i) => [key, i]));
      params.sort((a, b) => {
        const aIdx = orderMap.get(`${a.nodeId}|${a.attrName}`) ?? Number.MAX_SAFE_INTEGER;
        const bIdx = orderMap.get(`${b.nodeId}|${b.attrName}`) ?? Number.MAX_SAFE_INTEGER;
        return aIdx - bIdx;
      });
    }
    return params;
  }, [nodes]);

  useEffect(() => {
    onGraphParametersChange?.(graphParameters);
  }, [graphParameters, onGraphParametersChange]);

  const handleReorderGraphParameters = useCallback((orderedIds: string[]) => {
    graphParameterOrderRef.current = orderedIds;
    // Trigger re-computation of graphParameters so UI updates
    setNodes(prev => [...prev]);
    // Auto-save the order
    const graphNodes: Record<string, any> = {};
    for (const n of nodesRef.current) {
      const d = n.data as GraphNodeData;
      graphNodes[n.id] = {
        id: n.id, type: d.nodeType, title: d.title,
        x: n.position.x, y: n.position.y,
        width: d.size?.width || 160, height: d.size?.height || 80,
        shape: d.shape || 'round',
        propertyAttributes: d.propertyAttributes,
        properties: d.properties,
        dynamicPorts: d._dynamicPortNames?.map((name: string, idx: number) => ({
          portName: name, portIndex: idx,
          direction: 'output', capacity: 'single', portType: 'dynamic',
        })) || [],
      };
    }
    const graphEdges = edgesRef.current.map((e) => {
      const sourceNode = nodesRef.current.find(n => n.id === e.source);
      const targetNode = nodesRef.current.find(n => n.id === e.target);
      const sourceData = sourceNode?.data as GraphNodeData | undefined;
      const targetData = targetNode?.data as GraphNodeData | undefined;
      const sourceOutPorts = sourceData?.ports?.filter(p => p.type === 'out') || [];
      const targetInPorts = targetData?.ports?.filter(p => p.type === 'in') || [];
      const outputPortIndex = sourceOutPorts.findIndex(p => p.name === (e.sourceHandle || ''));
      const inputPortIndex = targetInPorts.findIndex(p => p.name === (e.targetHandle || ''));
      return {
        id: e.id,
        outputPortNodeId: e.source,
        outputPortIndex: outputPortIndex >= 0 ? outputPortIndex : 0,
        inputPortNodeId: e.target,
        inputPortIndex: inputPortIndex >= 0 ? inputPortIndex : 0,
        sourceHandle: e.sourceHandle,
        targetHandle: e.targetHandle,
      };
    });
    saveFullGraph(projectName, { graphNodes, graphEdges, graphParameterOrder: graphParameterOrderRef.current }).catch(() => {});
  }, [projectName]);

  useEffect(() => {
    onGraphParameterReorderRef?.(handleReorderGraphParameters);
  }, [handleReorderGraphParameters, onGraphParameterReorderRef]);

  const resolvedNodeTypes = useMemo(() => {
    const types: Record<string, any> = { GenericNode };
    for (const nt of nodeTypesList) types[nt.typeName] = GenericNode;
    return types;
  }, [nodeTypesList]);

  const edgeTypes = useMemo(() => ({ draggable: DraggableEdge }), []);

  const creatableNodeTypes = useMemo(
    () => nodeTypesList.filter(nt => nt.typeName !== 'on_execute' && nt.typeName !== 'OnExecuteNode'),
    [nodeTypesList]
  );

  const handleNodesChange = useCallback((changes: NodeChange<Node<GraphNodeData>>[]) => {
    if (ctrlPressedRef.current) {
      const filtered = changes.filter(change => {
        if (change.type === 'remove' && 'id' in change && isFixedNodeId(change.id)) return false;
        return true;
      });
      onNodesChange(filtered);
      return;
    }

    const filtered = changes.filter(change => {
      if (change.type === 'remove' && 'id' in change && isFixedNodeId(change.id)) return false;
      return true;
    });
    onNodesChange(filtered);
  }, [onNodesChange]);

  const onKeyDown = useCallback(() => {}, []);

  const refreshDynamicPorts = useCallback((nodeId: string, data: any) => {
    if (data?.graphNodes?.[nodeId]?.dynamicPorts) {
      const dp = data.graphNodes[nodeId].dynamicPorts;
      const newDynamicNames = new Set(dp.map((x: any) => x.portName));
      let removedNames = new Set<string>();
      setNodes(nds => nds.map(n => {
        if (n.id !== nodeId) return n;
        const d = n.data as GraphNodeData;
        const oldNames = new Set(d._dynamicPortNames || []);
        for (const name of oldNames) {
          if (!newDynamicNames.has(name)) removedNames.add(name);
        }
        const merged = mergeDynamicPorts(d.ports || [], d._dynamicPortNames, dp);
        return {
          ...n,
          data: {
            ...d,
            ports: merged.ports,
            _dynamicPortNames: merged.dynamicNames,
          },
        };
      }));
      if (removedNames.size > 0) {
        setEdges(eds => eds.filter(e => {
          if (e.source === nodeId && e.sourceHandle && removedNames.has(e.sourceHandle))
            return false;
          if (e.target === nodeId && e.targetHandle && removedNames.has(e.targetHandle))
            return false;
          return true;
        }));
      }
    }
    if (data?.graphParameters && Array.isArray(data.graphParameters)) {
      onGraphParametersChange?.(data.graphParameters);
    }
  }, [setNodes, setEdges, onGraphParametersChange]);

  const edgeChangeSaveTimerRef = useRef<ReturnType<typeof setTimeout> | null>(null);
  const edgeChangeNodesRef = useRef(new Set<string>());

  const refreshPortsAfterConnectionChange = useCallback((nodeId: string) => {
    edgeChangeNodesRef.current.add(nodeId);
    if (edgeChangeSaveTimerRef.current) clearTimeout(edgeChangeSaveTimerRef.current);
    edgeChangeSaveTimerRef.current = setTimeout(() => {
      edgeChangeSaveTimerRef.current = null;
      const affectedNodeIds = [...edgeChangeNodesRef.current];
      edgeChangeNodesRef.current.clear();
      const curNodes = nodesRef.current;
      const curEdges = edgesRef.current;
      const graphNodes: Record<string, any> = {};
      for (const node of curNodes) {
        const nd = node.data as GraphNodeData;
        if (!nd) continue;
        graphNodes[node.id] = {
          id: node.id,
          type: node.type,
          title: nd.title,
          x: Math.round(node.position.x),
          y: Math.round(node.position.y),
          width: Math.round(node.width ?? nd.size?.width ?? 160),
          height: Math.round(node.height ?? nd.size?.height ?? 80),
          shape: nd.shape,
          propertyAttributes: nd.propertyAttributes || [],
          properties: nd.properties || {},
        };
      }
      const graphEdges = curEdges.map(e => {
        const sourceNode = curNodes.find(n => n.id === e.source);
        const targetNode = curNodes.find(n => n.id === e.target);
        const sourceData = sourceNode?.data as GraphNodeData | undefined;
        const targetData = targetNode?.data as GraphNodeData | undefined;
        const sourceOutPorts = sourceData?.ports?.filter(p => p.type === 'out') || [];
        const targetInPorts = targetData?.ports?.filter(p => p.type === 'in') || [];
        const outputPortIndex = sourceOutPorts.findIndex(p => p.name === (e.sourceHandle || ''));
        const inputPortIndex = targetInPorts.findIndex(p => p.name === (e.targetHandle || ''));
        return {
          id: e.id,
          outputPortNodeId: e.source,
          outputPortIndex: outputPortIndex >= 0 ? outputPortIndex : 0,
          inputPortNodeId: e.target,
          inputPortIndex: inputPortIndex >= 0 ? inputPortIndex : 0,
          sourceHandle: e.sourceHandle,
          targetHandle: e.targetHandle,
        };
      });
      computeDynamicPorts(projectName, { graphNodes, graphEdges }).then((data: any) => {
        console.log('[computeDynamicPorts] sent graphNodes keys', Object.keys(graphNodes));
        for (const [id, gn] of Object.entries(graphNodes)) {
          const props = (gn as any).properties;
          if (props && Object.keys(props).length > 0) {
            console.log(`[computeDynamicPorts] sent  ${gn.type}(${id})  properties=`, props);
          }
        }
        console.log('[computeDynamicPorts] response', data);
        if (data?.graphNodes) {
          for (const nid of affectedNodeIds) {
            const gn = data.graphNodes[nid];
            if (gn) {
              refreshDynamicPorts(nid, data);
            }
          }
        }
        // Deferred disk persist so Execute sees latest state
        saveFullGraph(projectName, { graphNodes, graphEdges, graphParameterOrder: graphParameterOrderRef.current }).catch(() => {});
      }).catch(() => {});
    }, 150);
  }, [projectName, nodesRef, edgesRef, refreshDynamicPorts]);

  const handleEdgesChange = useCallback((changes: EdgeChange[]) => {
    for (const change of changes) {
      if (change.type === 'remove') {
        const edgeId = change.id;
        const edge = edgesRef.current.find(e => e.id === edgeId);
        if (edge) {
          if (edge.targetHandle && edge.targetHandle.startsWith('__prop_')) {
            const attrName = edge.targetHandle.replace('__prop_', '');
            setNodes(nds => nds.map(n => {
              if (n.id !== edge.target) return n;
              const data = n.data as GraphNodeData;
              const newProps = { ...data.properties };
              delete newProps[`__input_${attrName}`];
              return { ...n, data: { ...data, properties: newProps } };
            }));
          }
          refreshPortsAfterConnectionChange(edge.source);
          refreshPortsAfterConnectionChange(edge.target);
        }
      }
    }
    onEdgesChange(changes);
  }, [onEdgesChange, refreshPortsAfterConnectionChange]);

  const onConnect = useCallback(
    (connection: Connection) => {
      // Property handle connection
      if (connection.targetHandle && connection.targetHandle.startsWith('__prop_')) {
        const attrName = connection.targetHandle.replace('__prop_', '');
        const sourceNode = nodes.find(n => n.id === connection.source);
        const targetNode = nodes.find(n => n.id === connection.target);
        const sourcePort = sourceNode?.data.ports?.find((p: PortInfo) => p.name === connection.sourceHandle);
        const attr = targetNode?.data.propertyAttributes?.find((a: PropertyAttribute) => a.name === attrName);

        if (!sourcePort || !attr || !isTypeCompatible(sourcePort.portType, sourcePort.baseTypes, attr.type, attr.baseTypes, typeCompatibilityRef.current)) {
          reconnectingEdgeRef.current = null;
          pendingConnectionRef.current = null;
          return;
        }

        const { sourceColor, targetColor } = getEdgePortColors(nodes, connection.source, connection.sourceHandle, connection.target, connection.targetHandle);
        setEdges(eds => {
          const filtered = eds.filter(e => !(e.target === connection.target && e.targetHandle === connection.targetHandle));
          const newEdge: Edge = {
            id: `e_${connection.source}-${connection.sourceHandle}-${connection.target}-${connection.targetHandle}-${Math.random().toString(36).substring(2, 8)}`,
            source: connection.source!,
            target: connection.target!,
            sourceHandle: connection.sourceHandle,
            targetHandle: connection.targetHandle,
            type: 'draggable',
            data: { sourceColor, targetColor },
          };
          return [...filtered, newEdge];
        });

        setNodes(nds => nds.map(n => {
          if (n.id !== connection.target) return n;
          const data = n.data as GraphNodeData;
          return { ...n, data: { ...data, properties: { ...data.properties, [`__input_${attrName}`]: true } } };
        }));

        if (reconnectingEdgeRef.current) {
          reconnectingEdgeRef.current = null;
        }
        pendingConnectionRef.current = null;
        refreshPortsAfterConnectionChange(connection.target!);
        return;
      }

      const sourceNode = nodes.find(n => n.id === connection.source);
      const targetNode = nodes.find(n => n.id === connection.target);
      const sourcePort = sourceNode?.data.ports?.find((p: PortInfo) => p.name === connection.sourceHandle);
      const targetPort = targetNode?.data.ports?.find((p: PortInfo) => p.name === connection.targetHandle);
      if (!sourcePort || !targetPort || !isTypeCompatible(sourcePort.portType, sourcePort.baseTypes, targetPort.portType, targetPort.baseTypes, typeCompatibilityRef.current)) {
        reconnectingEdgeRef.current = null;
        pendingConnectionRef.current = null;
        return;
      }
      const { sourceColor, targetColor } = getEdgePortColors(nodes, connection.source, connection.sourceHandle, connection.target, connection.targetHandle);
      setEdges(eds => {
        let filtered = eds;
        if (sourcePort && !sourcePort.isArray) {
          filtered = filtered.filter(e => !(e.source === connection.source && e.sourceHandle === connection.sourceHandle));
        }
        if (targetPort && !targetPort.isArray) {
          filtered = filtered.filter(e => !(e.target === connection.target && e.targetHandle === connection.targetHandle));
        }
        const newEdge: Edge = {
          id: `e_${connection.source}-${connection.sourceHandle}-${connection.target}-${connection.targetHandle}-${Math.random().toString(36).substring(2, 8)}`,
          source: connection.source!,
          target: connection.target!,
          sourceHandle: connection.sourceHandle,
          targetHandle: connection.targetHandle,
          type: 'draggable',
          data: { sourceColor, targetColor },
        };
        return [...filtered, newEdge];
      });
      if (reconnectingEdgeRef.current) {
        reconnectingEdgeRef.current = null;
      }
      pendingConnectionRef.current = null;
      refreshPortsAfterConnectionChange(connection.source!);
      refreshPortsAfterConnectionChange(connection.target!);
    },
    [nodes, setEdges, setNodes, refreshPortsAfterConnectionChange],
  );

  const onReconnect = useCallback(
    (oldEdge: Edge, newConnection: Connection) => {
      // Handle old property edge cleanup
      if (oldEdge.targetHandle && oldEdge.targetHandle.startsWith('__prop_')) {
        const oldAttrName = oldEdge.targetHandle.replace('__prop_', '');
        setNodes(nds => nds.map(n => {
          if (n.id !== oldEdge.target) return n;
          const data = n.data as GraphNodeData;
          const newProps = { ...data.properties };
          delete newProps[`__input_${oldAttrName}`];
          return { ...n, data: { ...data, properties: newProps } };
        }));
      }

      // Handle new property edge setup
      if (newConnection.targetHandle && newConnection.targetHandle.startsWith('__prop_')) {
        const attrName = newConnection.targetHandle.replace('__prop_', '');
        const sourceNode = nodes.find(n => n.id === newConnection.source);
        const targetNode = nodes.find(n => n.id === newConnection.target);
        const sourcePort = sourceNode?.data.ports?.find((p: PortInfo) => p.name === newConnection.sourceHandle);
        const attr = targetNode?.data.propertyAttributes?.find((a: PropertyAttribute) => a.name === attrName);

        if (!sourcePort || !attr || !isTypeCompatible(sourcePort.portType, attr.type, typeCompatibilityRef.current)) {
          reconnectingEdgeRef.current = null;
          return;
        }

        setNodes(nds => nds.map(n => {
          if (n.id !== newConnection.target) return n;
          const data = n.data as GraphNodeData;
          return { ...n, data: { ...data, properties: { ...data.properties, [`__input_${attrName}`]: true } } };
        }));

        const { sourceColor, targetColor } = getEdgePortColors(nodes, newConnection.source, newConnection.sourceHandle, newConnection.target, newConnection.targetHandle);
        setEdges(eds => {
          const filtered = eds.filter(e => e.id !== oldEdge.id).filter(e => !(e.target === newConnection.target && e.targetHandle === newConnection.targetHandle));
          const newEdge: Edge = {
            ...oldEdge,
            source: newConnection.source!,
            target: newConnection.target!,
            sourceHandle: newConnection.sourceHandle,
            targetHandle: newConnection.targetHandle,
            type: 'draggable',
            data: { sourceColor, targetColor },
          };
          return [...filtered, newEdge];
        });
        reconnectingEdgeRef.current = null;
        refreshPortsAfterConnectionChange(oldEdge.target);
        refreshPortsAfterConnectionChange(newConnection.target!);
        return;
      }

      const sourceNode = nodes.find(n => n.id === newConnection.source);
      const targetNode = nodes.find(n => n.id === newConnection.target);
      const sourcePort = sourceNode?.data.ports?.find((p: PortInfo) => p.name === newConnection.sourceHandle);
      const targetPort = targetNode?.data.ports?.find((p: PortInfo) => p.name === newConnection.targetHandle);
      if (!sourcePort || !targetPort || !isTypeCompatible(sourcePort.portType, sourcePort.baseTypes, targetPort.portType, targetPort.baseTypes, typeCompatibilityRef.current)) {
        reconnectingEdgeRef.current = null;
        return;
      }
      const { sourceColor, targetColor } = getEdgePortColors(nodes, newConnection.source, newConnection.sourceHandle, newConnection.target, newConnection.targetHandle);
      setEdges(eds => {
        let filtered = eds.filter(e => e.id !== oldEdge.id);
        if (sourcePort && !sourcePort.isArray) {
          filtered = filtered.filter(e => !(e.source === newConnection.source && e.sourceHandle === newConnection.sourceHandle));
        }
        if (targetPort && !targetPort.isArray) {
          filtered = filtered.filter(e => !(e.target === newConnection.target && e.targetHandle === newConnection.targetHandle));
        }
        const newEdge: Edge = {
          ...oldEdge,
          source: newConnection.source!,
          target: newConnection.target!,
          sourceHandle: newConnection.sourceHandle,
          targetHandle: newConnection.targetHandle,
          type: 'draggable',
          data: { sourceColor, targetColor },
        };
        return [...filtered, newEdge];
      });
      reconnectingEdgeRef.current = null;
      refreshPortsAfterConnectionChange(oldEdge.source);
      refreshPortsAfterConnectionChange(oldEdge.target);
      refreshPortsAfterConnectionChange(newConnection.source!);
      refreshPortsAfterConnectionChange(newConnection.target!);
    },
    [nodes, setEdges, setNodes, refreshPortsAfterConnectionChange],
    );

  const removeReconnectingEdge = useCallback((knownEdge?: Edge) => {
    const edgeId = reconnectingEdgeRef.current;
    if (!edgeId) return;
    const edge = knownEdge ?? edgesRef.current.find(e => e.id === edgeId);
    if (edge?.targetHandle && edge.targetHandle.startsWith('__prop_')) {
      const attrName = edge.targetHandle.replace('__prop_', '');
      setNodes(nds => nds.map(n => {
        if (n.id !== edge.target) return n;
        const data = n.data as GraphNodeData;
        const newProps = { ...data.properties };
        delete newProps[`__input_${attrName}`];
        return { ...n, data: { ...data, properties: newProps } };
      }));
    }
    setEdges(eds => eds.filter(e => e.id !== edgeId));
    if (edge) {
      refreshPortsAfterConnectionChange(edge.source);
      refreshPortsAfterConnectionChange(edge.target);
    }
    reconnectingEdgeRef.current = null;
  }, [setEdges, setNodes, refreshPortsAfterConnectionChange]);

  const onReconnectStart = useCallback((_event: any, edge: Edge) => {
    reconnectingEdgeRef.current = edge.id;
  }, []);

  const onReconnectEnd = useCallback((_event: any, edge: Edge, _handleType: any, connectionState: any) => {
    if (reconnectingEdgeRef.current && !connectionState?.toNode) {
      removeReconnectingEdge(edge);
    }
  }, [removeReconnectingEdge]);

  const onConnectEnd = useCallback(
    (event: MouseEvent | TouchEvent, connectionState: any) => {
      if (!connectionState.fromNode || !connectionState.fromHandle) {
        removeReconnectingEdge();
        return;
      }
      if (connectionState.toNode) {
        reconnectingEdgeRef.current = null;
        return;
      }
      const fromNodeId = connectionState.fromNode.id;
      const fromHandleId = connectionState.fromHandle.id || connectionState.fromHandle;
      const fromNode = nodes.find(n => n.id === fromNodeId);
      if (!fromNode) return;
      const fromData = fromNode.data as GraphNodeData;
      const fromPort = fromData?.ports?.find(p => p.name === fromHandleId);
      const portType = fromPort?.portType;
      const clientX = 'clientX' in event ? event.clientX : 0;
      const clientY = 'clientY' in event ? event.clientY : 0;
      pendingConnectionRef.current = { source: fromNodeId, sourceHandle: fromHandleId, screenX: clientX, screenY: clientY };
      setCanvasMenu({ x: clientX, y: clientY, filterPortType: portType });
    },
    [nodes, setEdges],
  );

  const onCanvasContextMenu = useCallback((event: React.MouseEvent) => {
    event.preventDefault();
    pendingConnectionRef.current = null;
    setCanvasMenu({ x: event.clientX, y: event.clientY });
  }, []);

  const handleCanvasMenuSelect = useCallback((typeName: string) => {
    const nodeTypeInfo = nodeTypesList.find(t => t.typeName === typeName);
    if (!nodeTypeInfo) return;
    if (pendingConnectionRef.current) {
      setPortSelect({
        nodeTypeInfo,
        pendingFrom: { source: pendingConnectionRef.current.source, sourceHandle: pendingConnectionRef.current.sourceHandle },
        portType: canvasMenu?.filterPortType ?? '',
        screenX: pendingConnectionRef.current.screenX,
        screenY: pendingConnectionRef.current.screenY,
      });
      setCanvasMenu(null);
      return;
    }
    createNodeAtRef.current(typeName, canvasMenu?.x ?? 0, canvasMenu?.y ?? 0, null);
    setCanvasMenu(null);
  }, [canvasMenu, nodeTypesList]);

  const handleNodeContextMenu = useCallback((e: React.MouseEvent, nodeId: string) => {
    setNodeMenu({ x: e.clientX, y: e.clientY, nodeId });
  }, []);

  const handlePropertyContextMenu = useCallback((e: React.MouseEvent, nodeId: string, attrName: string) => {
    setPropertyMenu({ x: e.clientX, y: e.clientY, nodeId, attrName });
  }, []);

  const handleDeleteNode = useCallback((nodeId: string) => {
    if (isFixedNodeId(nodeId)) return;
    setNodes(nds => nds.filter(n => n.id !== nodeId));
    setEdges(eds => eds.filter(e => e.source !== nodeId && e.target !== nodeId));
  }, [setNodes, setEdges]);

  const handleToggleGraphParameter = useCallback((nodeId: string, attrName: string) => {
    setNodes(nds => nds.map(n => {
      if (n.id !== nodeId) return n;
      const data = n.data as GraphNodeData;
      const props = { ...data.properties };
      const key = `__param_${attrName}`;
      if (props[key]) {
        delete props[key];
      } else {
        props[key] = true;
      }
      return {
        ...n,
        data: { ...data, properties: props },
      };
    }));
  }, [setNodes]);

  const handlePortSelect = useCallback((port: PortInfo) => {
    if (!portSelect) return;
    const { nodeTypeInfo, pendingFrom, screenX, screenY } = portSelect;
    createNodeAtRef.current(nodeTypeInfo.typeName, screenX, screenY, {
      source: pendingFrom.source,
      sourceHandle: pendingFrom.sourceHandle,
      targetPort: port.name,
    });
    setPortSelect(null);
  }, [portSelect]);

  const createNodeAtRef = useRef<typeof createNodeAt>(() => {});

  const createNodeAt = useCallback((
    typeName: string,
    screenX: number,
    screenY: number,
    connectTo: { source: string; sourceHandle: string; targetPort: string } | null,
  ) => {
    if (!reactFlowWrapper.current || !reactFlowInstance.current) return;
    const position = reactFlowInstance.current.screenToFlowPosition({ x: screenX, y: screenY });
    const nodeTypeInfo = nodeTypesList.find(t => t.typeName === typeName);
    if (!nodeTypeInfo) return;
    const nodeId = 'node_' + Math.random().toString(36).substring(2, 10);
    const attr = nodeTypeInfo.propertyAttributes || [];
    const initProps: Record<string, any> = {};
    for (const a of attr) {
      initProps[a.name] = a.defaultValue ?? '';
    }
    const newNode: Node<GraphNodeData> = {
      id: nodeId,
      type: typeName,
      position,
      style: {
        borderRadius: '30px',
        width: 160,
        height: 80,
      },
      data: {
        nodeType: typeName,
        title: nodeTypeInfo.displayName || typeName,
        shape: 'round' as const,
        size: { width: 160, height: 80 },
        ports: nodeTypeInfo.ports,
        propertyAttributes: attr,
        properties: initProps,
        characters: characters || [],
      },
    };
    setNodes(nds => [...nds, newNode]);
    refreshPortsAfterConnectionChange(nodeId);
    if (connectTo) {
      const targetData = newNode.data;
      const targetInPorts = targetData.ports.filter(p => p.type === 'in');
      void targetInPorts.findIndex(p => p.name === connectTo.targetPort);
      const sourceNode = nodesRef.current.find(n => n.id === connectTo.source);
      const sourceData = sourceNode?.data as GraphNodeData | undefined;
      const sourcePort = sourceData?.ports?.find(p => p.name === connectTo.sourceHandle);
      const targetPort = targetData.ports.find(p => p.name === connectTo.targetPort);
      const sourceColor = sourcePort ? getPortColor(sourcePort.portType) : '#555';
      const targetColor = targetPort ? getPortColor(targetPort.portType) : '#555';
      const newEdge: Edge = {
        id: 'e_' + Math.random().toString(36).substring(2, 10),
        source: connectTo.source,
        sourceHandle: connectTo.sourceHandle,
        target: nodeId,
        targetHandle: connectTo.targetPort,
        type: 'draggable',
        data: { sourceColor, targetColor },
      };
      removeReconnectingEdge();
      setEdges(eds => [...eds, newEdge]);
    }
    pendingConnectionRef.current = null;
  }, [setNodes, setEdges, nodeTypesList, removeReconnectingEdge, refreshPortsAfterConnectionChange]);

  useEffect(() => {
    createNodeAtRef.current = createNodeAt;
  }, [createNodeAt]);

  const updateNodeProperty = useCallback((nodeId: string, attrName: string, value: any) => {
    console.log(`[updateNodeProperty] nodeId=${nodeId} attrName=${attrName} value=${JSON.stringify(value)} type=${typeof value}`);
    setNodes(nds => nds.map(n => {
      if (n.id !== nodeId) return n;
      const data = n.data as GraphNodeData;
      return {
        ...n,
        data: {
          ...data,
          properties: { ...data.properties, [attrName]: value },
        },
      };
    }));
    onPropertyChange?.(nodeId, attrName, value);
    refreshPortsAfterConnectionChange(nodeId);
  }, [setNodes, onPropertyChange, refreshPortsAfterConnectionChange]);

  const updateNodePorts = useCallback((nodeId: string, dynamicPorts: any[]) => {
    const newDynamicNames = new Set((dynamicPorts || []).map((dp: any) => dp.portName));
    let removedNames = new Set<string>();
    setNodes(nds => nds.map(n => {
      if (n.id !== nodeId) return n;
      const data = n.data as GraphNodeData;
      const oldNames = new Set(data._dynamicPortNames || []);
      for (const name of oldNames) {
        if (!newDynamicNames.has(name)) removedNames.add(name);
      }
      const merged = mergeDynamicPorts(data.ports || [], data._dynamicPortNames, dynamicPorts);
      return {
        ...n,
        data: {
          ...data,
          ports: merged.ports,
          _dynamicPortNames: merged.dynamicNames,
        },
      };
    }));
    if (removedNames.size > 0) {
      setEdges(eds => eds.filter(e => {
        if (e.source === nodeId && e.sourceHandle && removedNames.has(e.sourceHandle))
          return false;
        if (e.target === nodeId && e.targetHandle && removedNames.has(e.targetHandle))
          return false;
        return true;
      }));
    }
  }, [setNodes, setEdges]);

  const handleSave = useCallback(async () => {
    const curNodes = nodesRef.current;
    const curEdges = edgesRef.current;

    setSaveStatus('saving');

    try {
      const graphNodes: Record<string, any> = {};

      for (const node of curNodes) {
        const data = node.data as GraphNodeData;
        if (!data) continue;
        graphNodes[node.id] = {
          id: node.id,
          type: node.type,
          title: data.title,
          x: Math.round(node.position.x),
          y: Math.round(node.position.y),
          width: Math.round(node.width ?? data.size?.width ?? 160),
          height: Math.round(node.height ?? data.size?.height ?? 80),
          shape: data.shape,
          propertyAttributes: data.propertyAttributes || [],
          properties: data.properties || {},
        };
      }

      const graphEdges = curEdges.map(e => {
        const sourceNode = curNodes.find(n => n.id === e.source);
        const targetNode = curNodes.find(n => n.id === e.target);
        const sourceData = sourceNode?.data as GraphNodeData | undefined;
        const targetData = targetNode?.data as GraphNodeData | undefined;
        const sourceOutPorts = sourceData?.ports?.filter(p => p.type === 'out') || [];
        const targetInPorts = targetData?.ports?.filter(p => p.type === 'in') || [];
        const outputPortIndex = sourceOutPorts.findIndex(p => p.name === (e.sourceHandle || ''));
        const inputPortIndex = targetInPorts.findIndex(p => p.name === (e.targetHandle || ''));
        return {
          id: e.id,
          outputPortNodeId: e.source,
          outputPortIndex: outputPortIndex >= 0 ? outputPortIndex : 0,
          inputPortNodeId: e.target,
          inputPortIndex: inputPortIndex >= 0 ? inputPortIndex : 0,
          sourceHandle: e.sourceHandle,
          targetHandle: e.targetHandle,
        };
      });

      await saveFullGraph(projectName, { graphNodes, graphEdges, graphParameterOrder: graphParameterOrderRef.current });
      setSaveStatus('saved');
      initialNodesRef.current = JSON.parse(JSON.stringify(nodesRef.current));
      initialEdgesRef.current = JSON.parse(JSON.stringify(edgesRef.current));
      onDirtyChange?.(false);

      // Reload to refresh dynamic ports
      try {
        const freshData: any = await getGraph(projectName);
        if (freshData?.graphNodes) {
          const removedNamesByNode = new Map<string, Set<string>>();
          setNodes(nds => nds.map(n => {
            const gn = freshData.graphNodes[n.id];
            if (!gn) return n;
            const data = n.data as GraphNodeData;
            const newNames = new Set((gn.dynamicPorts || []).map((dp: any) => dp.portName));
            const oldNames = new Set(data._dynamicPortNames || []);
            const removed = new Set<string>();
            for (const name of oldNames) {
              if (!newNames.has(name)) removed.add(name);
            }
            if (removed.size > 0) removedNamesByNode.set(n.id, removed);
            const merged = mergeDynamicPorts(data.ports || [], data._dynamicPortNames, gn.dynamicPorts || []);
            return {
              ...n,
              data: {
                ...data,
                ports: merged.ports,
                _dynamicPortNames: merged.dynamicNames,
              },
            };
          }));
          if (removedNamesByNode.size > 0) {
            setEdges(eds => eds.filter(e => {
              if (e.sourceHandle) {
                const removed = removedNamesByNode.get(e.source);
                if (removed?.has(e.sourceHandle)) return false;
              }
              if (e.targetHandle) {
                const removed = removedNamesByNode.get(e.target);
                if (removed?.has(e.targetHandle)) return false;
              }
              return true;
            }));
          }
        }
      } catch {}
    } catch (err: any) {
      console.error('Save failed:', err);
      setSaveStatus('error');
    }
  }, [projectName, onDirtyChange, setNodes, setEdges]);

  useEffect(() => {
    onSaveStatusChange?.(saveStatus);
    if (saveStatus === 'saved') {
      const t = setTimeout(() => setSaveStatus('idle'), 2000);
      return () => clearTimeout(t);
    }
    if (saveStatus === 'error') {
      const t = setTimeout(() => setSaveStatus('idle'), 4000);
      return () => clearTimeout(t);
    }
  }, [saveStatus, onSaveStatusChange]);

  useEffect(() => {
    onSaveRef?.(handleSave);
  }, [onSaveRef, handleSave]);

  useEffect(() => {
    onUpdateNodePropertyRef?.(updateNodeProperty);
    onUpdateNodePortsRef?.(updateNodePorts);
  }, [onUpdateNodePropertyRef, updateNodeProperty, onUpdateNodePortsRef, updateNodePorts]);

  const graphCtxValue = useMemo(() => ({
    onNodeContextMenu: handleNodeContextMenu,
    onPropertyContextMenu: handlePropertyContextMenu,
    updateNodeProperty,
    nodes,
    edges,
  }), [handleNodeContextMenu, handlePropertyContextMenu, updateNodeProperty, nodes, edges]);

  if (loading) {
    return (
      <div style={{ display: 'flex', alignItems: 'center', justifyContent: 'center', color: 'var(--text-muted)', width: '100%', height: '100%' }}>
        Loading...
      </div>
    );
  }

  const nodeMenuNode = nodeMenu ? nodes.find(n => n.id === nodeMenu.nodeId) : undefined;
  const propertyMenuNode = propertyMenu ? nodes.find(n => n.id === propertyMenu.nodeId) : undefined;
  const propertyMenuAttr = propertyMenuNode?.data.propertyAttributes?.find(a => a.name === propertyMenu?.attrName);

  return (
    <div style={{ width: '100%', height: '100%', position: 'relative' }} ref={reactFlowWrapper} onContextMenu={onCanvasContextMenu} tabIndex={0} onKeyDown={onKeyDown}>
      <GraphContext.Provider value={graphCtxValue}>
        <ReactFlow
          nodes={nodes}
          edges={edges}
          onNodesChange={handleNodesChange}
          onEdgesChange={handleEdgesChange}
          onConnect={onConnect}
          onConnectEnd={onConnectEnd}
          onReconnect={onReconnect}
          onReconnectStart={onReconnectStart}
          onReconnectEnd={onReconnectEnd}
          nodeTypes={resolvedNodeTypes}
          edgeTypes={edgeTypes}
          onInit={instance => { reactFlowInstance.current = instance; }}
          fitView
          deleteKeyCode={['Delete', 'Backspace']}
          selectionOnDrag
          panOnDrag={[1]}
          defaultEdgeOptions={{ type: 'draggable', reconnectable: 'target' }}
          proOptions={{ hideAttribution: true }}
          snapToGrid={!ctrlPressedRef.current}
          snapGrid={[20, 20]}
        >
          <Background variant={BackgroundVariant.Dots} gap={20} size={1} />
          <Controls />
          <MiniMap
            nodeColor={theme.primary}
            nodeStrokeColor={theme.border}
            bgColor={theme.surface}
            maskColor={`${theme.bg}99`}
            maskStrokeColor={theme.primary}
            maskStrokeWidth={2}
          />
        </ReactFlow>
      </GraphContext.Provider>
      {canvasMenu && (
        <GraphMenu
          x={canvasMenu.x}
          y={canvasMenu.y}
          onSelect={handleCanvasMenuSelect}
          onClose={() => {
            setCanvasMenu(null);
            pendingConnectionRef.current = null;
            removeReconnectingEdge();
          }}
          nodeTypes={creatableNodeTypes}
          filterPortType={canvasMenu.filterPortType}
        />
      )}
      {nodeMenu && nodeMenuNode && (
        <NodeMenu
          x={nodeMenu.x}
          y={nodeMenu.y}
          nodeId={nodeMenu.nodeId}
          nodeTitle={nodeMenuNode.data.title || nodeMenuNode.data.nodeType}
          isFixed={isFixedNodeId(nodeMenuNode.id)}
          onDelete={handleDeleteNode}
          onClose={() => setNodeMenu(null)}
        />
      )}
      {propertyMenu && propertyMenuNode && propertyMenuAttr && (
        <PropertyMenu
          x={propertyMenu.x}
          y={propertyMenu.y}
          attrName={propertyMenu.attrName}
          displayName={propertyMenuAttr.displayName}
          isGraphParameter={!!propertyMenuNode.data.properties?.[`__param_${propertyMenu.attrName}`]}
          onToggleGraphParameter={() => handleToggleGraphParameter(propertyMenu.nodeId, propertyMenu.attrName)}
          onClose={() => setPropertyMenu(null)}
        />
      )}
      {portSelect && (
        <PortSelectModal
          nodeTypeName={portSelect.nodeTypeInfo.typeName}
          compatiblePorts={portSelect.nodeTypeInfo.ports.filter(p => {
            if (p.type === 'in') return isTypeCompatible(portSelect.portType, portSelect.baseTypes || [], p.portType, p.baseTypes, typeCompatibilityRef.current);
            return false;
          })}
          onSelect={handlePortSelect}
          onCancel={() => {
            setPortSelect(null);
            pendingConnectionRef.current = null;
            removeReconnectingEdge();
          }}
        />
      )}
    </div>
  );
}
