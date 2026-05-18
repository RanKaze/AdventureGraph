import { api } from './api';

export function getGraphNodeTypes() {
  return api("/api/graphs/node-types");
}

export function getTypeCompatibility(): Promise<Record<string, string[]>> {
  return api("/api/graphs/type-compatibility");
}

export function listGraphs(): Promise<string[]> {
  return api("/api/graphs");
}

export function getGraph(name: string) {
  return api(`/api/graphs/${encodeURIComponent(name)}`);
}

export function createGraph(name: string) {
  return api(`/api/graphs/${encodeURIComponent(name)}`, { method: "POST" });
}

export function deleteGraph(name: string) {
  return api(`/api/graphs/${encodeURIComponent(name)}`, { method: "DELETE" });
}

export function saveFullGraph(name: string, body: { graphNodes: Record<string, any>; graphEdges: any[]; graphParameterOrder?: string[] }) {
  return api(`/api/graphs/${encodeURIComponent(name)}`, {
    method: "PUT",
    body: JSON.stringify(body),
  });
}

export function updateGraphNodeProperty(name: string, nodeId: string, attrName: string, value: any) {
  return api(`/api/graphs/${encodeURIComponent(name)}/parameters`, {
    method: "POST",
    headers: { "Content-Type": "application/json" },
    body: JSON.stringify({ nodeId, attrName, value }),
  });
}

export function computeDynamicPorts(name: string, body: { graphNodes: Record<string, any>; graphEdges: any[] }) {
  return api(`/api/graphs/${encodeURIComponent(name)}/compute-dynamic-ports`, {
    method: "POST",
    body: JSON.stringify(body),
  });
}

export function getTypeFields(typeName: string): Promise<{ path: string; displayName: string; type: string }[]> {
  return api(`/api/graphs/types/${encodeURIComponent(typeName)}/fields`);
}
