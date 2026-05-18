import React from 'react';
import { InputText, InputTextarea } from './InputText';
import type { Character } from '../../types';
import type { NestedField } from '../graph/types';
import Selector from './Selector';
import FieldPathEditor from './FieldPathEditor';
import { selectFolder } from '../../services/files';
import TreeCanvas from './TreeCanvas';

function isIntegerType(type: string): boolean {
  const t = type.toLowerCase();
  return t === 'int32' || t === 'int64' || t === 'int' || t === 'long';
}

function isFloatType(type: string): boolean {
  const t = type.toLowerCase();
  return t === 'single' || t === 'double' || t === 'decimal' || t === 'float';
}

function isBoolType(type: string): boolean {
  const t = type.toLowerCase();
  return t === 'boolean' || t === 'bool';
}

function isEnumType(_type: string, isEnum?: boolean, enumValues?: string[]): boolean {
  return !!(isEnum && enumValues && enumValues.length > 0);
}

function isEnumerableStrType(_type: string, isEnumerableString?: boolean, enumValues?: string[]): boolean {
  return !!(isEnumerableString && enumValues && enumValues.length > 0);
}

function isCharacterType(type: string): boolean {
  return type.toLowerCase() === 'character';
}

function isPathType(type: string): boolean {
  return type.toLowerCase() === 'path';
}

function parseListType(type: string): { isList: boolean; elementType: string } {
  const listMatch = type.match(/^List<(.+)>$/i);
  if (listMatch) return { isList: true, elementType: listMatch[1] };
  const arrMatch = type.match(/^(.+)\[\]$/);
  if (arrMatch) return { isList: true, elementType: arrMatch[1] };
  return { isList: false, elementType: '' };
}

function getDefaultValueForType(type: string, fields?: NestedField[]): any {
  if (fields && fields.length > 0) {
    const obj: Record<string, any> = {};
    for (const f of fields) {
      obj[f.name] = f.defaultValue ?? getDefaultValueForType(f.type, f.fields);
    }
    return obj;
  }
  const t = type.toLowerCase();
  if (t === 'path' || t === 'string') return '';
  if (t === 'int32' || t === 'int64' || t === 'int' || t === 'long') return 0;
  if (t === 'single' || t === 'double' || t === 'decimal' || t === 'float') return 0;
  if (t === 'boolean' || t === 'bool') return false;
  return {}; // fallback for complex types without field metadata
}

/* --------------------------------------------------------------- */
/*  Path editor                                                    */
/* --------------------------------------------------------------- */
interface PathEditorProps {
  value: any;
  onChange: (val: any) => void;
  className?: string;
  style?: React.CSSProperties;
}

function PathEditor({ value, onChange, className, style }: PathEditorProps) {
  const handleBrowse = async () => {
    const path = await selectFolder();
    if (path != null) {
      onChange(path);
    }
  };

  return (
    <div className="path-property-editor">
      <InputText
        type="text"
        className={className || 'graph-node-input'}
        value={value ?? ''}
        onChange={(v) => onChange(v)}
        style={style}
      />
      <button
        type="button"
        className="path-browse-btn"
        onClick={handleBrowse}
        title="Browse folder"
      >
        …
      </button>
    </div>
  );
}

/* --------------------------------------------------------------- */
/*  List editor                                                    */
/* --------------------------------------------------------------- */
interface ListEditorProps {
  elementType: string;
  value: any;
  onChange: (val: any) => void;
  className?: string;
  characters?: Character[];
}

function ListEditor({ elementType, value, onChange, className, characters }: ListEditorProps) {
  const items = Array.isArray(value) ? value : [];
  const [dragOverIndex, setDragOverIndex] = React.useState<number | null>(null);

  const handleAdd = () => {
    const defaultVal = getDefaultValueForType(elementType);
    onChange([...items, defaultVal]);
  };

  const handleRemove = (index: number) => {
    const next = [...items];
    next.splice(index, 1);
    onChange(next);
  };

  const handleItemChange = (index: number, newVal: any) => {
    const next = [...items];
    next[index] = newVal;
    onChange(next);
  };

  const handleDragStart = (e: React.DragEvent, index: number) => {
    e.stopPropagation();
    e.dataTransfer.setData('text/plain', String(index));
    e.dataTransfer.effectAllowed = 'move';
  };

  const handleDragOver = (e: React.DragEvent, index: number) => {
    e.preventDefault();
    e.stopPropagation();
    e.dataTransfer.dropEffect = 'move';
    setDragOverIndex(index);
  };

  const handleDragLeave = (e: React.DragEvent) => {
    e.stopPropagation();
    setDragOverIndex(null);
  };

  const handleDrop = (e: React.DragEvent, targetIndex: number) => {
    e.preventDefault();
    e.stopPropagation();
    const sourceIndex = parseInt(e.dataTransfer.getData('text/plain'), 10);
    setDragOverIndex(null);
    if (
      Number.isNaN(sourceIndex) ||
      sourceIndex === targetIndex ||
      sourceIndex < 0 ||
      sourceIndex >= items.length
    ) {
      return;
    }
    const next = [...items];
    const [moved] = next.splice(sourceIndex, 1);
    next.splice(targetIndex, 0, moved);
    onChange(next);
  };

  return (
    <div className="list-property-editor">
      {items.length > 0 && (
        <div className="list-property-header">
          <span className="list-property-count">Size: {items.length}</span>
        </div>
      )}
      {items.map((item, idx) => (
        <div
          key={idx}
          className={`list-property-item ${dragOverIndex === idx ? 'list-property-item-dragover' : ''}`}
          draggable
          onDragStart={(e) => handleDragStart(e, idx)}
          onDragOver={(e) => handleDragOver(e, idx)}
          onDragLeave={handleDragLeave}
          onDrop={(e) => handleDrop(e, idx)}
        >
          <span
            className="list-property-drag-handle"
            title="Drag to reorder"
          >
            ≡
          </span>
          <span className="list-property-index">[{idx}]</span>
          <div className="list-property-item-control">
            <PropertyDrawer
              type={elementType}
              value={item}
              onChange={(v) => handleItemChange(idx, v)}
              className={className}
              characters={characters}
            />
          </div>
          <button
            type="button"
            className="list-property-remove-btn"
            onClick={() => handleRemove(idx)}
            title="Remove"
          >
            −
          </button>
        </div>
      ))}
      <button
        type="button"
        className="list-property-add-btn"
        onClick={handleAdd}
      >
        + Add
      </button>
    </div>
  );
}

/* --------------------------------------------------------------- */
/*  Complex type editor (Unity-style nested inspector)             */
/* --------------------------------------------------------------- */
interface ComplexTypeEditorProps {
  fields: NestedField[];
  value: any;
  onChange: (val: any) => void;
  characters?: Character[];
  depth?: number;
}

function ComplexTypeEditor({ fields, value, onChange, characters, depth = 0 }: ComplexTypeEditorProps) {
  const obj = value && typeof value === 'object' && !Array.isArray(value) ? value : {};

  return (
    <div className={`complex-type-editor depth-${Math.min(depth, 2)}`}>
      {fields.map((field) => (
        <div key={field.name} className="complex-field-row">
          <span className="complex-field-label">{field.displayName}</span>
          <div className="complex-field-control">
            <PropertyDrawer
              type={field.type}
              value={obj[field.name] ?? field.defaultValue ?? getDefaultValueForType(field.type, field.fields)}
              onChange={(val) => onChange({ ...obj, [field.name]: val })}
              characters={characters}
              isEnum={field.isEnum}
              enumValues={field.enumValues}
              isEnumerableString={field.isEnumerableString}
              fields={field.fields}
            />
          </div>
        </div>
      ))}
    </div>
  );
}

/* --------------------------------------------------------------- */
/*  Main PropertyDrawer                                            */
/* --------------------------------------------------------------- */
export interface PropertyDrawerProps {
  type: string;
  value: any;
  onChange: (val: any) => void;
  className?: string;
  characters?: Character[];
  isEnum?: boolean;
  enumValues?: string[];
  isEnumerableString?: boolean;
  multiline?: boolean;
  fields?: NestedField[];
  nodeId?: string;
  style?: React.CSSProperties;
}

export default function PropertyDrawer({
  type,
  value,
  onChange,
  className,
  characters,
  isEnum,
  enumValues,
  isEnumerableString,
  multiline,
  fields,
  nodeId,
  style,
}: PropertyDrawerProps) {
  const { isList, elementType } = parseListType(type);

  if (isList) {
    return (
      <ListEditor
        elementType={elementType}
        value={value}
        onChange={onChange}
        className={className}
        characters={characters}
      />
    );
  }

  if (type === 'FieldPath') {
    return (
      <FieldPathEditor
        value={value}
        onChange={onChange}
        nodeId={nodeId}
      />
    );
  }

  if (fields && fields.length > 0) {
    return (
      <ComplexTypeEditor
        fields={fields}
        value={value}
        onChange={onChange}
        characters={characters}
      />
    );
  }

  if (isPathType(type)) {
    return (
      <PathEditor
        value={value}
        onChange={onChange}
        className={className}
        style={style}
      />
    );
  }

  if (isCharacterType(type)) {
    const charList = characters || [];
    const options = charList.map((c) => ({ value: c.id, label: c.name || c.id }));
    // Support both legacy string value and new object { characterId, activeNodeId }
    const charValue = typeof value === 'object' && value !== null ? value.characterId : value;
    const activeNodeId = typeof value === 'object' && value !== null ? value.activeNodeId : '';
    const selectedChar = charList.find(c => c.id === charValue);
    const charNodes = selectedChar?.nodes ?? {};
    const rootNode = Object.values(charNodes).find(n => !n.parentId);
    const rootId = rootNode?.id || '';
    return (
      <div style={{ display: 'flex', flexDirection: 'column', gap: 8 }}>
        <Selector
          options={options}
          value={charValue ?? ''}
          onChange={(v) => {
            const newChar = charList.find(c => c.id === v);
            const newNodes = newChar?.nodes ?? {};
            const newRoot = Object.values(newNodes).find(n => !n.parentId);
            onChange(v ? { characterId: v, activeNodeId: newRoot?.id || '' } : null);
          }}
          showNoneOption
          noneLabel="[None]"
        />
        {selectedChar && rootId && (
          <div style={{ maxHeight: 200, overflowY: 'auto', border: '1px solid var(--border)', borderRadius: 4 }}>
            <TreeCanvas
              nodes={charNodes as any}
              rootId={rootId}
              activeId={activeNodeId || ''}
              headerText="Memory Tree"
              onSelectNode={(nodeId) => {
                onChange({ characterId: selectedChar.id, activeNodeId: nodeId });
              }}
            />
          </div>
        )}
      </div>
    );
  }

  if (isEnumType(type, isEnum, enumValues)) {
    return (
      <select
        className={className || 'graph-node-input'}
        style={style}
        value={value ?? ''}
        onChange={(e) => onChange(e.target.value)}
      >
        {enumValues!.map((v) => (
          <option key={v} value={v}>{v}</option>
        ))}
      </select>
    );
  }

  if (isEnumerableStrType(type, isEnumerableString, enumValues)) {
    const selected = Array.isArray(value) ? value : [];
    return (
      <select
        className={className || 'graph-node-input'}
        style={style}
        multiple
        size={Math.min(3, enumValues!.length)}
        value={selected}
        onChange={(e) => {
          const opts = Array.from(e.target.selectedOptions).map((o) => o.value);
          onChange(opts);
        }}
      >
        {enumValues!.map((v) => (
          <option key={v} value={v}>{v}</option>
        ))}
      </select>
    );
  }

  if (isBoolType(type)) {
    return (
      <label className="bool-toggle">
        <input
          type="checkbox"
          checked={!!value}
          onChange={(e) => onChange(e.target.checked)}
        />
        <span className="bool-toggle-track">
          <span className="bool-toggle-knob" />
        </span>
      </label>
    );
  }

  if (isIntegerType(type)) {
    return (
      <input
        className={className || 'graph-node-input'}
        style={style}
        type="number"
        step="1"
        value={value ?? 0}
        onChange={(e) => {
          const raw = e.target.value;
          if (raw === '' || raw === '-') {
            onChange(0);
            return;
          }
          const parsed = parseInt(raw, 10);
          onChange(Number.isNaN(parsed) ? 0 : parsed);
        }}
      />
    );
  }

  if (isFloatType(type)) {
    return (
      <input
        className={className || 'graph-node-input'}
        style={style}
        type="number"
        step="any"
        value={value ?? 0}
        onChange={(e) => onChange(e.target.value === '' ? 0 : parseFloat(e.target.value))}
      />
    );
  }

  if (multiline) {
    return (
      <InputTextarea
        className={className || 'graph-node-input'}
        style={style}
        value={value ?? ''}
        onChange={(v) => onChange(v)}
      />
    );
  }

  return (
    <InputText
      type="text"
      className={className || 'graph-node-input'}
      style={style}
      value={value ?? ''}
      onChange={(v) => onChange(v)}
    />
  );
}
