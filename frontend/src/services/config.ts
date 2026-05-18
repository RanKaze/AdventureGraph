import { api, apiRaw } from './api';

export function listConfigs(): Promise<string[]> {
  return api("/api/configs");
}

export function readConfig(name: string): Promise<string | null> {
  return apiRaw(`/api/configs/${encodeURIComponent(name)}`)
    .then(r => r.status === 404 ? null : r.text());
}

export function writeConfig(name: string, content: string) {
  return api(`/api/configs/${encodeURIComponent(name)}`, {
    method: "POST",
    body: content,
  });
}

export function deleteConfigFile(name: string) {
  return api(`/api/configs/${encodeURIComponent(name)}`, { method: "DELETE" });
}
