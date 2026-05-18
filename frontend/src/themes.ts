export interface ThemeConfig {
  name: string;
  bg: string;
  bgGradient: string;
  surface: string;
  surfaceTransparent: string;
  border: string;
  text: string;
  textMuted: string;
  textSecondary: string;
  primary: string;
  danger: string;
  userMsg: string;
}

export const THEME_STORAGE_KEY = 'AdventureGraph-theme';

export const BUILT_IN_THEMES: ThemeConfig[] = [
  {
    name: 'Midnight',
    bg: '#1e1e1e',
    bgGradient: '#1e1e1e',
    surface: 'rgba(255, 255, 255, 0.06)',
    surfaceTransparent: 'rgba(255, 255, 255, 0.03)',
    border: 'rgba(255, 255, 255, 0.08)',
    text: '#cccccc',
    textMuted: 'rgba(255, 255, 255, 0.4)',
    textSecondary: 'rgba(255, 255, 255, 0.55)',
    primary: '#4ec9b0',
    danger: '#f44336',
    userMsg: '#4ec9b0',
  },
  {
    name: 'Light',
    bg: '#f5f5f7',
    bgGradient: 'linear-gradient(160deg, #f5f5f7 0%, #ffffff 50%, #f0f0f5 100%)',
    surface: 'rgba(255, 255, 255, 0.8)',
    surfaceTransparent: 'rgba(255, 255, 255, 0.5)',
    border: 'rgba(0, 0, 0, 0.06)',
    text: '#1a1a2e',
    textMuted: 'rgba(0, 0, 0, 0.4)',
    textSecondary: 'rgba(0, 0, 0, 0.55)',
    primary: '#0071e3',
    danger: '#ff3b30',
    userMsg: '#0071e3',
  },
];

export function themeToCSSVars(t: ThemeConfig): Record<string, string> {
  return {
    '--bg': t.bg,
    '--bg-gradient': t.bgGradient,
    '--surface': t.surface,
    '--surface-transparent': t.surfaceTransparent,
    '--border': t.border,
    '--text': t.text,
    '--text-muted': t.textMuted,
    '--text-secondary': t.textSecondary,
    '--primary': t.primary,
    '--danger': t.danger,
    '--user-msg': t.userMsg,
  };
}

export function CSSVarsToTheme(name: string, vars: Record<string, string>): ThemeConfig {
  return {
    name,
    bg: vars['--bg'] || '#000',
    bgGradient: vars['--bg-gradient'] || 'linear-gradient(160deg, #0a0a0f 0%, #0d1117 100%)',
    surface: vars['--surface'] || 'rgba(255,255,255,0.06)',
    surfaceTransparent: vars['--surface-transparent'] || 'rgba(255,255,255,0.03)',
    border: vars['--border'] || 'rgba(255,255,255,0.08)',
    text: vars['--text'] || '#fff',
    textMuted: vars['--text-muted'] || 'rgba(255,255,255,0.4)',
    textSecondary: vars['--text-secondary'] || 'rgba(255,255,255,0.55)',
    primary: vars['--primary'] || '#00d4ff',
    danger: vars['--danger'] || '#ff4757',
    userMsg: vars['--user-msg'] || '#00d4ff',
  };
}

export function loadTheme(): ThemeConfig {
  try {
    const stored = localStorage.getItem(THEME_STORAGE_KEY);
    if (stored) {
      const parsed = JSON.parse(stored);
      if (parsed && parsed.bg) return parsed as ThemeConfig;
    }
  } catch {}
  return BUILT_IN_THEMES[0];
}

export function saveTheme(t: ThemeConfig) {
  localStorage.setItem(THEME_STORAGE_KEY, JSON.stringify(t));
}

export function exportThemeJSON(t: ThemeConfig): string {
  return JSON.stringify(t, null, 2);
}

export function importThemeJSON(json: string): ThemeConfig | null {
  try {
    const parsed = JSON.parse(json);
    if (parsed && parsed.bg && parsed.surface && parsed.text) {
      return {
        name: parsed.name || 'Imported',
        bg: parsed.bg,
        bgGradient: parsed.bgGradient || 'linear-gradient(160deg, #0a0a0f 0%, #0d1117 100%)',
        surface: parsed.surface || 'rgba(255,255,255,0.06)',
        surfaceTransparent: parsed.surfaceTransparent || 'rgba(255,255,255,0.03)',
        border: parsed.border || 'rgba(255,255,255,0.08)',
        text: parsed.text,
        textMuted: parsed.textMuted || 'rgba(255,255,255,0.4)',
        textSecondary: parsed.textSecondary || 'rgba(255,255,255,0.55)',
        primary: parsed.primary || '#00d4ff',
        danger: parsed.danger || '#ff4757',
        userMsg: parsed.userMsg || '#00d4ff',
      };
    }
  } catch {}
  return null;
}
