import type React from 'react';
import { getPortColor } from './types';

export interface PortShape {
  /** Complete CSS properties for the Handle element.
   *  Use this to define color, size, borders, clip-path, etc.
   */
  style: React.CSSProperties;
}

/** Registry of custom port shapes keyed by port type name.
 *  Register new shapes here or via `registerPortShape` to extend the system.
 */
const PORT_SHAPE_REGISTRY: Record<string, PortShape> = {
  Execution: {
    style: {
      width: 10,
      height: 10,
      background: '#ffffff',
      borderRadius: 0,
      clipPath: 'polygon(0% 0%, 100% 50%, 0% 100%)',
    },
  },
};

/** Resolve the visual shape for a given port type.
 *  Falls back to a sensible default when no custom shape is registered.
 */
export function getPortShape(portType: string, isArray: boolean): PortShape {
  const registered = PORT_SHAPE_REGISTRY[portType];
  if (registered) {
    return registered;
  }
  return {
    style: {
      background: getPortColor(portType),
      borderRadius: isArray ? '2px' : '50%',
      width: isArray ? 10 : 8,
      height: isArray ? 10 : 8,
    },
  };
}

/** Register a custom port shape at runtime.
 *  Useful for plugins or dynamic node type loading.
 */
export function registerPortShape(portType: string, shape: PortShape): void {
  PORT_SHAPE_REGISTRY[portType] = shape;
}
