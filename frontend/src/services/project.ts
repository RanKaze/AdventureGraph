import { api } from './api';

export function listProjects(): Promise<string[]> {
  return api("/api/projects");
}

export function getProject(name: string): Promise<any> {
  return api(`/api/projects/${encodeURIComponent(name)}/full`);
}

export function createProject(name: string): Promise<any> {
  return api(`/api/projects/${encodeURIComponent(name)}`, { method: "POST" });
}

export function saveProject(name: string, data: any) {
  return api(`/api/projects/${encodeURIComponent(name)}/full`, {
    method: "PUT",
    body: JSON.stringify(data),
  });
}

export function deleteProjectFile(name: string) {
  return api(`/api/projects/${encodeURIComponent(name)}`, { method: "DELETE" });
}

export function setActiveNode(name: string, nodeId: string) {
  return api(`/api/projects/${encodeURIComponent(name)}/nodes/${nodeId}/active`, { method: "POST" });
}

export function createChildNode(name: string, parentId: string) {
  return api(`/api/projects/${encodeURIComponent(name)}/nodes/${parentId}/children`, { method: "POST" });
}

export function deleteNode(name: string, nodeId: string) {
  return api(`/api/projects/${encodeURIComponent(name)}/nodes/${nodeId}`, { method: "DELETE" });
}

export function getContextMessages(name: string, nodeId: string) {
  return api(`/api/projects/${encodeURIComponent(name)}/nodes/${nodeId}/context`);
}

export function getChildren(name: string, nodeId: string) {
  return api(`/api/projects/${encodeURIComponent(name)}/nodes/${nodeId}/children`);
}

export function appendMessage(name: string, nodeId: string, role: string, content: string, reasoning?: string) {
  return api(`/api/projects/${encodeURIComponent(name)}/nodes/${nodeId}/messages`, {
    method: "POST",
    body: JSON.stringify({ role, content, reasoning }),
  });
}

export function rollbackMessage(name: string, messageId: string) {
  return api(`/api/projects/${encodeURIComponent(name)}/messages/${messageId}/rollback`, { method: "POST" });
}

export function updateProjectSettings(name: string, settings: any) {
  return api(`/api/projects/${encodeURIComponent(name)}/settings`, {
    method: "PUT",
    body: JSON.stringify(settings),
  });
}

