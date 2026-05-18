import { useState, useRef, useCallback, useEffect } from 'react';
import PropertyDrawer from '../shared/PropertyDrawer';
import SidebarModulePanel from '../shared/SidebarModulePanel';
import type { NestedField } from './types';

export interface GraphParameter {
  nodeId: string;
  nodeTitle: string;
  attrName: string;
  displayName: string;
  type: string;
  value: any;

  fields?: NestedField[];
  isEnum?: boolean;
  enumValues?: string[];
  isEnumerableString?: boolean;
}

interface GraphParameterPanelProps {
  parameters: GraphParameter[];
  onChange?: (nodeId: string, attrName: string, value: any) => void;
  onDisplayNameChange?: (nodeId: string, attrName: string, displayName: string) => void;
  onInputHeightChange?: (nodeId: string, attrName: string, height: number) => void;
  onReorder?: (orderedIds: string[]) => void;
  displayNameOverrides?: Record<string, string>;
  inputHeights?: Record<string, number>;
  characters?: any[];
  /**
   * Graph Authoring System:
   * When true (default), the panel is wrapped in a SidebarModulePanel with title "Graph Parameters".
   * Set to false when this panel is rendered inside another SidebarModulePanel
   * (e.g., in the Project Graph Runtime System's project settings panel).
   */
  wrapInModulePanel?: boolean;
}

export default function GraphParameterPanel({
  parameters,
  onChange,
  onDisplayNameChange,
  onInputHeightChange,
  onReorder,
  displayNameOverrides,
  inputHeights,
  characters,
  wrapInModulePanel = true,
}: GraphParameterPanelProps) {
  const [dragOverKey, setDragOverKey] = useState<string | null>(null);

  const handleDragStart = useCallback((e: React.DragEvent, key: string) => {
    e.dataTransfer.setData('text/plain', key);
    e.dataTransfer.effectAllowed = 'move';
    const el = e.currentTarget as HTMLElement;
    el.style.opacity = '0.4';
  }, []);

  const handleDragEnd = useCallback((e: React.DragEvent) => {
    const el = e.currentTarget as HTMLElement;
    el.style.opacity = '1';
    setDragOverKey(null);
  }, []);

  const handleDragOver = useCallback((e: React.DragEvent, key: string) => {
    e.preventDefault();
    e.dataTransfer.dropEffect = 'move';
    setDragOverKey(key);
  }, []);

  const handleDragLeave = useCallback((e: React.DragEvent) => {
    e.preventDefault();
    setDragOverKey(null);
  }, []);

  const handleDrop = useCallback((e: React.DragEvent, targetKey: string) => {
    e.preventDefault();
    setDragOverKey(null);
    if (!onReorder) return;
    const fromKey = e.dataTransfer.getData('text/plain');
    if (!fromKey || fromKey === targetKey) return;
    const currentIds = parameters.map(p => `${p.nodeId}|${p.attrName}`);
    const fromIdx = currentIds.indexOf(fromKey);
    const toIdx = currentIds.indexOf(targetKey);
    if (fromIdx === -1 || toIdx === -1) return;
    const next = [...currentIds];
    next.splice(fromIdx, 1);
    next.splice(toIdx, 0, fromKey);
    onReorder(next);
  }, [parameters, onReorder]);

  const content = parameters.length === 0 ? (
    <div className="graph-parameter-panel-empty">No graph parameters</div>
  ) : (
    <div className="graph-parameter-panel-list">
      {parameters.map((param) => {
        const key = `${param.nodeId}|${param.attrName}`;
        const displayName = displayNameOverrides?.[key] ?? param.displayName;
        const inputHeight = inputHeights?.[key];
        const isStringType = param.type.toLowerCase() === 'string';
        const draggable = !!onReorder;
        return (
          <div
            key={key}
            className={`graph-parameter-slot${dragOverKey === key ? ' drag-over' : ''}${draggable ? ' draggable' : ''}`}
            draggable={draggable}
            onDragStart={(e) => handleDragStart(e, key)}
            onDragEnd={handleDragEnd}
            onDragOver={(e) => handleDragOver(e, key)}
            onDragLeave={handleDragLeave}
            onDrop={(e) => handleDrop(e, key)}
          >
            <div className="graph-parameter-slot-label">
              {draggable && (
                <span className="graph-parameter-drag-handle" title="Drag to reorder">≡</span>
              )}
              <span className="graph-parameter-slot-node">{param.nodeTitle}</span>
              <span className="graph-parameter-slot-sep">›</span>
              {onDisplayNameChange ? (
                <input
                  className="graph-parameter-slot-attr graph-parameter-slot-attr-editable"
                  value={displayName}
                  onChange={(e) => onDisplayNameChange(param.nodeId, param.attrName, e.target.value)}
                  title="Edit display name"
                />
              ) : (
                <span className="graph-parameter-slot-attr">{displayName}</span>
              )}
            </div>
            {onChange ? (
              <ResizableInputWrapper
                height={inputHeight}
                onHeightChange={(h) => onInputHeightChange?.(param.nodeId, param.attrName, h)}
              >
                <PropertyDrawer
                  type={param.type}
                  value={param.value}
                  onChange={(val) => onChange(param.nodeId, param.attrName, val)}
                  className="graph-parameter-slot-input"
                  characters={characters}
                  isEnum={param.isEnum}
                  enumValues={param.enumValues}
                  isEnumerableString={param.isEnumerableString}
                  fields={param.fields}
                  multiline={isStringType}
                />
              </ResizableInputWrapper>
            ) : (
              <div className="graph-parameter-slot-value">
                {typeof param.value === 'boolean'
                  ? param.value ? 'true' : 'false'
                  : String(param.value ?? '')}
              </div>
            )}
          </div>
        );
      })}
    </div>
  );

  if (!wrapInModulePanel) {
    return content;
  }

  return (
    <SidebarModulePanel title="Graph Parameters">
      {content}
    </SidebarModulePanel>
  );
}

/* ---- Resizable input wrapper ---- */
interface ResizableInputWrapperProps {
  height?: number;
  onHeightChange?: (height: number) => void;
  children: React.ReactNode;
}

function ResizableInputWrapper({ height, onHeightChange, children }: ResizableInputWrapperProps) {
  if (!onHeightChange) {
    return <>{children}</>;
  }

  const [resizing, setResizing] = useState(false);
  const [liveHeight, setLiveHeight] = useState<number | null>(null);
  const resizeRef = useRef<{ startY: number; origH: number }>({ startY: 0, origH: 0 });

  const handleResizeStart = useCallback((e: React.PointerEvent) => {
    e.preventDefault();
    e.stopPropagation();
    setResizing(true);
    const wrapper = (e.currentTarget as HTMLElement).closest('.graph-parameter-input-wrapper') as HTMLElement;
    const rect = wrapper.getBoundingClientRect();
    resizeRef.current = { startY: e.clientY, origH: rect.height };
    setLiveHeight(rect.height);
    (e.target as HTMLElement).setPointerCapture(e.pointerId);
  }, []);

  useEffect(() => {
    if (!resizing) return;
    const handleMove = (e: PointerEvent) => {
      const dh = Math.max(28, resizeRef.current.origH + e.clientY - resizeRef.current.startY);
      setLiveHeight(dh);
    };
    const handleUp = () => {
      setResizing(false);
      if (liveHeight != null) {
        onHeightChange(liveHeight);
      }
      setLiveHeight(null);
    };
    document.addEventListener('pointermove', handleMove);
    document.addEventListener('pointerup', handleUp);
    return () => {
      document.removeEventListener('pointermove', handleMove);
      document.removeEventListener('pointerup', handleUp);
    };
  }, [resizing, liveHeight, onHeightChange]);

  const displayHeight = resizing && liveHeight != null ? liveHeight : height;

  return (
    <div
      className={`graph-parameter-input-wrapper${resizing ? ' resizing' : ''}`}
      style={displayHeight ? { height: displayHeight } : undefined}
    >
      <div className="graph-parameter-input-inner">{children}</div>
      <div className="graph-parameter-input-resize" onPointerDown={handleResizeStart} />
    </div>
  );
}
