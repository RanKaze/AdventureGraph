import { api } from './api';

export function getConfig(name: string): Promise<any> {
  return api(`/api/configs/${encodeURIComponent(name)}`);
}

export function saveConfig(name: string, value: any): Promise<any> {
  return api(`/api/configs/${encodeURIComponent(name)}`, {
    method: 'POST',
    body: JSON.stringify(value),
  });
}
