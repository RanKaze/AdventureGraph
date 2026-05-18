import { api } from './api';
import type { Character } from '../types';

// Global character API (stored independently from projects)
export function listGlobalCharacters(): Promise<Character[]> {
  return api("/api/characters");
}

export function createGlobalCharacter(char: Partial<Character>): Promise<Character> {
  return api("/api/characters", {
    method: "POST",
    body: JSON.stringify(char),
  });
}

export function updateGlobalCharacter(id: string, char: Character): Promise<Character> {
  return api(`/api/characters/${encodeURIComponent(id)}`, {
    method: "PUT",
    body: JSON.stringify(char),
  });
}

export function deleteGlobalCharacter(id: string) {
  return api(`/api/characters/${encodeURIComponent(id)}`, { method: "DELETE" });
}

export function initGlobalCharacter(id: string): Promise<Character> {
  return api(`/api/characters/${encodeURIComponent(id)}/init`, { method: "POST" });
}
