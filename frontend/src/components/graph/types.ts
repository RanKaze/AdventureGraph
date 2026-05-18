export interface PortInfo {
  name: string;
  displayName: string;
  type: 'in' | 'out';
  isArray: boolean;
  portType: string;
  baseTypes: string[];
}

export interface NestedField {
  name: string;
  displayName: string;
  type: string;
  defaultValue: any;
  isEnum?: boolean;
  enumValues?: string[];
  isEnumerableString?: boolean;
  fields?: NestedField[];
}

export interface PropertyAttribute {
  name: string;
  displayName: string;
  type: string;
  defaultValue: any;
  isEnum?: boolean;
  enumValues?: string[];
  isEnumerableString?: boolean;
  baseTypes: string[];
  fields?: NestedField[];
}

export interface NodeTypeInfo {
  typeName: string;
  displayName: string;
  ports: PortInfo[];
  propertyAttributes: PropertyAttribute[];
}

export interface GraphNodeData extends Record<string, unknown> {
  nodeType: string;
  title: string;
  shape: 'rectangle' | 'round';
  size: { width: number; height: number };
  ports: PortInfo[];
  propertyAttributes: PropertyAttribute[];
  properties: Record<string, any>;
  isFixed?: boolean;
  characters?: any[];
  _dynamicPortNames?: string[];
}

function stringHash(str: string): number {
  let h = 0;
  for (let i = 0; i < str.length; i++) h = ((h << 5) - h) + str.charCodeAt(i);
  return Math.abs(h);
}

export function getPortColor(portType: string): string {
  const map: Record<string, string> = {
    'String': '#4fc3f7',
    'Int32': '#ff9800',
    'Int64': '#ff9800',
    'Single': '#9c27b0',
    'Double': '#9c27b0',
    'Decimal': '#9c27b0',
    'Boolean': '#4caf50',
    'Character': '#e91e63',
    'Object': '#e0e0e0',
    'Execution': '#ffffff',
  };
  return map[portType] || `hsl(${stringHash(portType) % 360}, 70%, 60%)`;
}
