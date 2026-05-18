import { api } from './api';

declare global {
  interface Window {
    electronAPI?: {
      selectFolder: () => Promise<string | null>;
      readFile: (filePath: string) => Promise<string | null>;
      writeFile: (filePath: string, content: string) => Promise<boolean>;
      listFiles: (dirPath: string) => Promise<string[]>;
    };
  }
}

export const isElectron = typeof window !== 'undefined' && !!window.electronAPI;

export function browseFolder() {
  return api("/api/files/select-folder");
}

export async function selectFolder(): Promise<string | null> {
  if (isElectron && window.electronAPI) {
    return window.electronAPI.selectFolder();
  }
  const result = await browseFolder();
  return result?.path || null;
}

export function readFile(filePath: string): Promise<string | null> {
  if (isElectron) return window.electronAPI!.readFile(filePath);
  return Promise.resolve(null);
}

export function writeFile(filePath: string, content: string): Promise<boolean> {
  if (isElectron) return window.electronAPI!.writeFile(filePath, content);
  return Promise.resolve(false);
}

export function listFiles(dirPath: string): Promise<string[]> {
  if (isElectron) return window.electronAPI!.listFiles(dirPath);
  return Promise.resolve([]);
}

export function fileToBase64(file: File): Promise<string> {
  return new Promise((resolve, reject) => {
    const reader = new FileReader();
    reader.onload = () => resolve(reader.result as string);
    reader.onerror = reject;
    reader.readAsDataURL(file);
  });
}
