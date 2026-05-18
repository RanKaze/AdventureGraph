import { useState, useRef, useEffect, useCallback } from 'react';
import { Handle, Position, NodeResizer, type NodeProps, type Node, useReactFlow, useUpdateNodeInternals } from '@xyflow/react';
import type { GraphNodeData } from '../types';
import { getPortShape } from '../portShapes';
import { LockIcon } from '../../shared/Icons';
import { InputText } from '../../shared/InputText';
import PropertyRow from './PropertyRow';
import { useGraphContext } from '../GraphContext';

type GenericNodeType = Node<GraphNodeData>;

export default function GenericNode({ id, data, selected }: NodeProps<GenericNodeType>) {
  const { updateNodeData } = useReactFlow();
  const updateNodeInternals = useUpdateNodeInternals();
  const nodeRef = useRef<HTMLDivElement>(null);
  const propsRef = useRef(data.properties || {});
  propsRef.current = data.properties || {};
  const ports = data.ports || [];
  const props = data.properties || {};
  const propertyAttributes = data.propertyAttributes || [];
  const displayText = data.title || data.nodeType;
  const isFixedNode = !!data.isFixed;

  const [isRenaming, setIsRenaming] = useState(false);
  const [renameValue, setRenameValue] = useState(displayText);
  const renameInputRef = useRef<HTMLInputElement>(null);

  const inPorts = ports.filter((p) => p.type === 'in');
  const outPorts = ports.filter((p) => p.type === 'out');

  function shortType(t: string): string {
    return t || 'object';
  }

  const debounceTimerRef = useRef<ReturnType<typeof setTimeout> | null>(null);

  const handleChange = (attrName: string, value: any) => {
    updateNodeData(id, {
      properties: { ...props, [attrName]: value },
    } as Partial<GraphNodeData>);
    if (debounceTimerRef.current) clearTimeout(debounceTimerRef.current);
    debounceTimerRef.current = setTimeout(() => {
      graphCtx.updateNodeProperty?.(id, attrName, propsRef.current[attrName] ?? value);
    }, 100);
  };

  const graphCtx = useGraphContext();

  const handleNodeContextMenu = useCallback((e: React.MouseEvent) => {
    if (graphCtx.onNodeContextMenu) {
      e.preventDefault();
      e.stopPropagation();
      graphCtx.onNodeContextMenu(e, id);
    }
  }, [graphCtx, id]);

  const handlePropertyContextMenu = useCallback((e: React.MouseEvent, attrName: string) => {
    if (graphCtx.onPropertyContextMenu) {
      graphCtx.onPropertyContextMenu(e, id, attrName);
    }
  }, [graphCtx, id]);

  const portsKey = ports.map(p => `${p.name}:${p.type}`).sort().join(',');

  // Observe property row height changes to keep handle positions in sync
  useEffect(() => {
    const nodeEl = nodeRef.current;
    if (!nodeEl) return;

    const propRows = nodeEl.querySelectorAll('.graph-node-prop');
    if (propRows.length === 0) return;

    const ro = new ResizeObserver(() => {
      requestAnimationFrame(() => updateNodeInternals(id));
    });

    propRows.forEach((row) => ro.observe(row));
    return () => ro.disconnect();
  }, [id, propertyAttributes.length, portsKey, updateNodeInternals]);

  // Update handle positions when property input state changes
  const inputFlagsKey = Object.keys(props)
    .filter(k => k.startsWith('__input_'))
    .sort()
    .map(k => `${k}=${JSON.stringify(props[k])}`)
    .join('|');

  useEffect(() => {
    const raf = requestAnimationFrame(() => updateNodeInternals(id));
    return () => cancelAnimationFrame(raf);
  }, [id, inputFlagsKey, propertyAttributes.length, portsKey, updateNodeInternals]);

  const handleDoubleClick = () => {
    if (isFixedNode) return;
    setIsRenaming(true);
    setRenameValue(displayText);
  };

  const handleRenameSubmit = () => {
    const trimmed = renameValue.trim();
    if (trimmed && trimmed !== data.nodeType) {
      updateNodeData(id, { title: trimmed } as Partial<GraphNodeData>);
    } else if (!trimmed) {
      updateNodeData(id, { title: '' } as Partial<GraphNodeData>);
    }
    setIsRenaming(false);
  };

  const handleRenameKeyDown = (e: React.KeyboardEvent<HTMLInputElement>) => {
    if (e.key === 'Enter' && !(e.nativeEvent as KeyboardEvent).isComposing) {
      handleRenameSubmit();
    } else if (e.key === 'Escape') {
      setIsRenaming(false);
      setRenameValue(displayText);
    }
  };

  useEffect(() => {
    if (isRenaming && renameInputRef.current) {
      renameInputRef.current.focus();
      renameInputRef.current.select();
    }
  }, [isRenaming]);

  return (
    <div
      ref={nodeRef}
      className={`graph-node generic-node ${isFixedNode ? 'graph-node-fixed' : ''} ${selected ? 'graph-node-selected' : ''}`}
      onContextMenu={handleNodeContextMenu}
    >
      {!isFixedNode && (
        <NodeResizer
          isVisible={selected}
          minWidth={100}
          minHeight={40}
          onResizeEnd={(_event, params) => {
            updateNodeData(id, { size: { width: params.width, height: params.height } } as Partial<GraphNodeData>);
          }}
        />
      )}
      <div className="graph-node-header">
        {isFixedNode && <span className="graph-node-fixed-icon"><LockIcon size={12} /></span>}
        {isRenaming ? (
          <InputText
            ref={renameInputRef}
            className="graph-node-rename-input"
            value={renameValue}
            onChange={setRenameValue}
            onBlur={handleRenameSubmit}
            onKeyDown={handleRenameKeyDown}
            onClick={(e) => e.stopPropagation()}
          />
        ) : (
          <span className="graph-node-title" onDoubleClick={handleDoubleClick} style={{ cursor: isFixedNode ? 'default' : 'text' }}>{displayText}</span>
        )}
      </div>
      {(propertyAttributes.length > 0 || ports.length > 0) && (
        <div className="graph-node-body">
          {ports.length > 0 && (
            <div className="graph-node-ports">
              {Array.from({ length: Math.max(inPorts.length, outPorts.length) }).map((_, i) => (
                <div key={i} className="graph-node-port-row">
                  {inPorts[i] ? (
                    <>
                      <Handle
                        type="target"
                        position={Position.Left}
                        id={inPorts[i].name}
                        title={`${inPorts[i].displayName}: ${shortType(inPorts[i].portType)}`}
                        style={{
                          left: 0,
                          top: '50%',
                          transform: 'translate(-50%, -50%)',
                          ...getPortShape(inPorts[i].portType, inPorts[i].isArray).style,
                        }}
                      />
                      <span className="graph-node-port-label">{inPorts[i].displayName}</span>
                    </>
                  ) : (
                    <span />
                  )}
                  <div style={{ flex: 1 }} />
                  {outPorts[i] ? (
                    <>
                      <span className="graph-node-port-label">{outPorts[i].displayName}</span>
                      <Handle
                        type="source"
                        position={Position.Right}
                        id={outPorts[i].name}
                        title={`${outPorts[i].displayName}: ${shortType(outPorts[i].portType)}`}
                        style={{
                          right: 0,
                          top: '50%',
                          transform: 'translate(50%, -50%)',
                          ...getPortShape(outPorts[i].portType, outPorts[i].isArray).style,
                        }}
                      />
                    </>
                  ) : (
                    <span />
                  )}
                </div>
              ))}
            </div>
          )}
          {propertyAttributes.map((attr) => (
            <PropertyRow
              key={attr.name}
              attr={attr}
              value={props[attr.name] ?? attr.defaultValue ?? ''}
              isGraphParameter={!!props[`__param_${attr.name}`]}

              isInput={!!props[`__input_${attr.name}`]}
              onChange={(val) => handleChange(attr.name, val)}
              onContextMenu={(e) => handlePropertyContextMenu(e, attr.name)}
              characters={data.characters as any[] | undefined}
              nodeId={id}
            />
          ))}
        </div>
      )}
    </div>
  );
}
