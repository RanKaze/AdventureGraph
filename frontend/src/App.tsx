import { useState, useCallback, useRef, useEffect, useMemo } from "react";
import RightSidebar from "./components/shared/RightSidebar";
import ChatDisplay from "./components/chat/ChatDisplay";
import ChatInput from "./components/chat/ChatInput";
import Bubble from "./components/chat/Bubble";
import NewProjectModal from "./components/project/NewProjectModal";
import ConfirmModal from "./components/project/ConfirmModal";
import DebugModal from "./components/shared/DebugModal";
import GraphPage from "./components/graph/GraphPage";
import ThemeSettingsPanel from "./components/shared/ThemeSettingsPanel";
import type { ProjectSettings, Message, ProjectData, Character } from "./types";
import { getRootNodeId } from "./types/character";
import type { BubbleItem } from "./types/project";
import type { GraphParameter } from "./components/graph/GraphParameterPanel";
import { FolderIcon, GraphIcon, PersonIcon, PaletteIcon, SidebarIcon } from "./components/shared/Icons";
import ContextTool from "./components/shared/ContextTool";
import type { ThemeConfig } from "./themes";
import { loadTheme, saveTheme, themeToCSSVars } from "./themes";
import * as API from "./services";
import { getGraph, updateGraphNodeProperty } from "./services/graph";
import { getConfig, saveConfig } from "./services/configs";
import "./App.css";

const DEFAULT_PROJECT_SETTINGS: ProjectSettings = {
};

const WORKSPACE_KEY = "adventure-graph-workspace";

interface WorkspaceState {
  currentProject?: string;
  currentGraph?: string;
  contextMode?: 'project' | 'character' | 'graph';
  characterId?: string;
}

function loadWorkspace(): WorkspaceState {
  try {
    const stored = localStorage.getItem(WORKSPACE_KEY);
    if (stored) return JSON.parse(stored);
  } catch {}
  return {};
}

function saveWorkspace(state: WorkspaceState) {
  localStorage.setItem(WORKSPACE_KEY, JSON.stringify(state));
}

export default function App() {
  const [rightSidebarOpen, setRightSidebarOpen] = useState(true);
  const [loading, setLoading] = useState(false);
  const [streamingContent, setStreamingContent] = useState("");
  const [streamingReasoning, setStreamingReasoning] = useState("");
  const [bubbles, setBubbles] = useState<BubbleItem[]>([]);
  const [pendingOptions, setPendingOptions] = useState<{ question: string; options: string[] } | null>(null);
  const [projectNames, setProjectNames] = useState<string[]>([]);
  const [currentProject, setCurrentProject] = useState<string | null>(null);
  const [projectData, setProjectData] = useState<ProjectData | null>(null);
  const [newProjectModalOpen, setNewProjectModalOpen] = useState(false);
  const [deleteConfirmModalOpen, setDeleteConfirmModalOpen] = useState(false);
  const [characters, setCharacters] = useState<Character[]>([]);
  const [contextMode, setContextMode] = useState<'project' | 'character' | 'graph'>('project');
  const [character, setCharacter] = useState<Character | null>(null);
  const [currentGraph, setCurrentGraph] = useState<string | null>(null);
  const [graphNames, setGraphNames] = useState<string[]>([]);
  const [newGraphModalOpen, setNewGraphModalOpen] = useState(false);
  const [deleteGraphConfirmOpen, setDeleteGraphConfirmOpen] = useState(false);
  const [theme, setTheme] = useState<ThemeConfig>(loadTheme);
  const [themeSettingsOpen, setThemeSettingsOpen] = useState(false);
  const [floatingPos, setFloatingPos] = useState<{ x: number; y: number }>({ x: window.innerWidth - 160, y: window.innerHeight - 60 });
  const [floatingDragging, setFloatingDragging] = useState(false);
  const floatingDragRef = useRef<{ startX: number; startY: number; origX: number; origY: number; panelW: number; panelH: number } | null>(null);
  const floatingPosRef = useRef(floatingPos);
  floatingPosRef.current = floatingPos;
  const floatingPosLoadedRef = useRef(false);
  const floatingPanelRef = useRef<HTMLDivElement>(null);
  const [graphDirty, setGraphDirty] = useState(false);
  const [graphSaveStatus, setGraphSaveStatus] = useState<'idle' | 'saving' | 'saved' | 'error'>('idle');
  const [graphSaveConfirmOpen, setGraphSaveConfirmOpen] = useState(false);
  const [pendingContextMode, setPendingContextMode] = useState<'project' | 'character' | 'graph' | null>(null);
  const [debugModalOpen, setDebugModalOpen] = useState(false);
  const [debugModalData, setDebugModalData] = useState<{ info: string; nodeId?: string; nodeType?: string; targetJson?: string }>({ info: "" });
  const [graphParameters, setGraphParameters] = useState<GraphParameter[]>([]);
  const graphSaveRef = useRef<(() => void) | null>(null);
  const graphUpdateNodePropertyRef = useRef<((nodeId: string, attrName: string, value: any) => void) | null>(null);
  const graphUpdateNodePortsRef = useRef<((nodeId: string, dynamicPorts: any[]) => void) | null>(null);
  const graphParameterReorderRef = useRef<((orderedIds: string[]) => void) | null>(null);
  const activeStreamingBubbleIdRef = useRef<string | null>(null);
  const scrollRef = useRef<HTMLDivElement>(null);
  const abortRef = useRef<AbortController | null>(null);
  const sessionIdRef = useRef<string>("");
  const projectCharacterRef = useRef<Character | null>(null);
  projectCharacterRef.current = character;

  const themeCSSVars = useMemo(() => themeToCSSVars(theme), [theme]);

  const clampFloatingPos = useCallback((pos: { x: number; y: number }) => {
    const panel = floatingPanelRef.current;
    const pw = panel ? panel.offsetWidth : 60;
    const ph = panel ? panel.offsetHeight : 60;
    return {
      x: Math.max(0, Math.min(window.innerWidth - pw, pos.x)),
      y: Math.max(0, Math.min(window.innerHeight - ph, pos.y)),
    };
  }, []);

  useEffect(() => {
    console.log("[BUBBLE STATE CHANGED] bubbles.length=", bubbles.length, "bubbles=", JSON.stringify(bubbles));
  }, [bubbles]);

  useEffect(() => {
    const root = document.documentElement;
    Object.entries(themeCSSVars).forEach(([key, value]) => {
      root.style.setProperty(key, value);
    });
  }, [themeCSSVars]);

  const handleApplyTheme = useCallback((t: ThemeConfig) => {
    setTheme(t);
    saveTheme(t);
    setThemeSettingsOpen(false);
  }, []);

  useEffect(() => {
    const workspace = loadWorkspace();
    API.listProjects().then((names) => {
      setProjectNames(names);
      const restored = workspace.currentProject && names.includes(workspace.currentProject) ? workspace.currentProject : null;
      if (restored) {
        setCurrentProject(restored);
      } else if (names.length > 0 && !workspace.currentProject) {
        setCurrentProject(names[0]);
      }
    });
    API.listGlobalCharacters().then((allChars) => {
      setCharacters(allChars);
      if (workspace.characterId && workspace.contextMode === 'character') {
        const found = allChars.find(c => c.id === workspace.characterId);
        if (found) {
          setCharacter(found);
          setContextMode('character');
          return;
        }
      }
    });
    API.listGraphs().then((names) => {
      if (Array.isArray(names)) {
        setGraphNames(names);
        const restored = workspace.currentGraph && names.includes(workspace.currentGraph) ? workspace.currentGraph : null;
        if (restored) {
          setCurrentGraph(restored);
          if (workspace.contextMode === 'graph') setContextMode('graph');
        } else if (names.length > 0 && !workspace.currentGraph) {
          setCurrentGraph(names[0]);
        }
      }
    });
  }, []);

  useEffect(() => {
    saveWorkspace({
      currentProject: currentProject ?? undefined,
      currentGraph: currentGraph ?? undefined,
      contextMode,
      characterId: character?.id,
    });
  }, [currentProject, currentGraph, contextMode, character]);

  useEffect(() => {
    if (currentProject) {
      API.getProject(currentProject).then((data) => {
        if (data) setProjectData(data);
      });
    } else {
      setProjectData(null);
    }
  }, [currentProject]);

  useEffect(() => {
    console.log("[Bubble useEffect] loading=", loading, "projectActiveNodeId=", projectData?.projectActiveNodeId);
    if (projectData?.projectActiveNodeId && projectData.nodes) {
      const walk = (nodeId: string): BubbleItem[] => {
        const node = projectData.nodes[nodeId];
        if (!node) return [];
        const nodeBubbles = node.bubbles || [];
        if (node.parentId) {
          const parentBubbles = walk(node.parentId);
          return [...parentBubbles, ...nodeBubbles];
        }
        return [...nodeBubbles];
      };
      const allBubbles = walk(projectData.projectActiveNodeId);
      console.log("[Bubble useEffect] SETTING bubbles from ancestor chain:", allBubbles);
      setBubbles(prev => {
        // Backend async saves (e.g. BubbleNode.SaveBubbleAsync) lag behind SSE bubbles.
        // When a bubble exists in both projectData and local state, prefer the local
        // version (SSE may have delivered newer content after the last async save).
        // Also preserve any bubbles that exist in state but haven't been persisted yet.
        const allIds = new Set(allBubbles.map(b => b.id));
        const preserved = prev.filter(b => !allIds.has(b.id));
        const merged = allBubbles.map(b => prev.find(p => p.id === b.id) ?? b);
        return [...merged, ...preserved];
      });
    } else {
      console.log("[Bubble useEffect] CLEARING bubbles");
      setBubbles([]);
    }
  }, [projectData, loading]);

  useEffect(() => {
    if (!currentGraph || contextMode === 'graph') {
      if (!currentGraph) setGraphParameters([]);
      return;
    }
    getGraph(currentGraph).then((data: any) => {
      if (data?.graphParameters && Array.isArray(data.graphParameters)) {
        setGraphParameters(data.graphParameters);
      } else {
        setGraphParameters([]);
      }
    }).catch(() => {
      setGraphParameters([]);
    });
  }, [currentGraph, contextMode]);

  const refreshProjects = useCallback(async () => {
    const names = await API.listProjects();
    setProjectNames(names);
    return names;
  }, []);

  const baseProjectSettings: ProjectSettings = projectData?.project_settings ?? DEFAULT_PROJECT_SETTINGS;

  const [projectSettings, setProjectSettings] = useState<ProjectSettings>(baseProjectSettings);
  const lastSyncedSettingsRef = useRef(projectData?.project_settings);

  useEffect(() => {
    const incoming = projectData?.project_settings;
    if (incoming && incoming !== lastSyncedSettingsRef.current) {
      lastSyncedSettingsRef.current = incoming;
      setProjectSettings(incoming);
    }
  }, [projectData?.project_settings]);

  const saveDebounceRef = useRef<ReturnType<typeof setTimeout> | null>(null);
  const pendingSaveRef = useRef<ProjectSettings | null>(null);

  const saveProjectSettingsToBackend = useCallback((ps: ProjectSettings) => {
    if (!currentProject) return;
    pendingSaveRef.current = ps;
    if (saveDebounceRef.current) clearTimeout(saveDebounceRef.current);
    saveDebounceRef.current = setTimeout(() => {
      saveDebounceRef.current = null;
      if (pendingSaveRef.current) {
        API.updateProjectSettings(currentProject, pendingSaveRef.current).catch(() => {});
      }
    }, 800);
  }, [currentProject]);

  const handleSaveProjectSettings = useCallback((ps: ProjectSettings) => {
    setProjectSettings(ps);
    saveProjectSettingsToBackend(ps);
  }, [saveProjectSettingsToBackend]);

  const contextMessages: Message[] = useMemo(() => {
    if (contextMode === 'character' && character) {
      const walk = (nodeId: string): Message[] => {
        const node = character.nodes?.[nodeId];
        if (!node) return [];
        const nodeMessages: Message[] = [];
        if (node.userMessage) {
          nodeMessages.push({ id: node.id + '-user', role: 'user', content: node.userMessage });
        }
        nodeMessages.push(...node.messages);
        if (node.parentId) {
          const parentPath = walk(node.parentId);
          return [...parentPath, ...nodeMessages];
        }
        return nodeMessages;
      };
      const currentNodeId = getRootNodeId(character);
      return walk(currentNodeId || '');
    }
    if (contextMode === 'project' && projectData && currentProject) {
      const walk = (nodeId: string): Message[] => {
        const node = projectData.nodes[nodeId];
        if (!node) return [];
        const nodeMessages: Message[] = [];
        if (node.userMessage) {
          nodeMessages.push({ id: node.id + '-user', role: 'user', content: node.userMessage });
        }
        nodeMessages.push(...node.messages);
        if (node.parentId) {
          const parentPath = walk(node.parentId);
          return [...parentPath, ...nodeMessages];
        }
        return nodeMessages;
      };
      return walk(projectData.projectActiveNodeId);
    }
    return [];
  }, [contextMode, character, projectData, currentProject]);

  useEffect(() => {
    if (!scrollRef.current) return;
    const el = scrollRef.current;
    const isAtBottom = el.scrollHeight - el.scrollTop - el.clientHeight < 60;
    if (isAtBottom) {
      el.scrollTop = el.scrollHeight;
    }
  }, [streamingContent, streamingReasoning, contextMessages]);

  const handleProjectChange = useCallback(async (name: string) => {
    if (abortRef.current) {
      abortRef.current.abort();
      abortRef.current = null;
    }
    setStreamingContent("");
    setStreamingReasoning("");
    setCurrentProject(name);
    const data = await API.getProject(name);
    if (data) setProjectData(data);
  }, []);

  const handleActiveNodeChange = useCallback(async (nodeId: string) => {
    if (!currentProject) return;
    // Clear bubbles immediately so stale bubbles from previous node don't persist
    setBubbles([]);
    const data = await API.setActiveNode(currentProject, nodeId);
    if (data) setProjectData(data);
  }, [currentProject]);

  const handleCreateProject = useCallback(async (name: string) => {
    const data = await API.createProject(name);
    setCurrentProject(name);
    setProjectData(data);
    await refreshProjects();
    setNewProjectModalOpen(false);
  }, [refreshProjects]);

  const handleDeleteProject = useCallback(async (name: string) => {
    await API.deleteProjectFile(name);
    const names = await refreshProjects();
    if (currentProject === name) {
      if (names.length > 0) {
        setCurrentProject(names[0]);
        const data = await API.getProject(names[0]);
        if (data) setProjectData(data);
      } else {
        setCurrentProject(null);
        setProjectData(null);
      }
    }
    setDeleteConfirmModalOpen(false);
  }, [refreshProjects, currentProject]);

  const handleEnterCharacterContext = useCallback(async (char: Character) => {
    let charData = char;
    if (!char.initialized || !char.nodes || Object.keys(char.nodes).length === 0) {
      const data = await API.initGlobalCharacter(char.id);
      if (data) {
        charData = data;
        setCharacters(prev => prev.map(c => c.id === char.id ? data : c));
      }
    }
    setCharacter(charData);
    setContextMode('character');
  }, []);

  const handleBackToProject = useCallback(() => {
    setCharacter(null);
    setContextMode('project');
  }, []);

  const handleSelectCharacterNode = useCallback(async (nodeId: string) => {
    const charId = projectCharacterRef.current?.id;
    if (!charId) return;
    const data = await API.api(`/api/characters/${encodeURIComponent(charId)}/nodes/${encodeURIComponent(nodeId)}/select`, { method: "POST" });
    if (data) {
      setCharacter(data);
      setCharacters(prev => prev.map(c => c.id === charId ? data : c));
    }
  }, []);

  const handleDeleteCharacterNode = useCallback(async (nodeId: string) => {
    const charId = projectCharacterRef.current?.id;
    if (!charId) return;
    const data = await API.api(`/api/characters/${encodeURIComponent(charId)}/nodes/${encodeURIComponent(nodeId)}`, { method: "DELETE" });
    if (data) {
      setCharacter(data);
      setCharacters(prev => prev.map(c => c.id === charId ? data : c));
    }
  }, []);

  const handleDeleteNode = useCallback(async (nodeId: string) => {
    if (!currentProject) return;
    const data = await API.deleteNode(currentProject, nodeId);
    if (data) setProjectData(data);
  }, [currentProject]);

  useEffect(() => {
    getConfig('floating-execute-pos').then((data) => {
      if (data && typeof data.x === 'number' && typeof data.y === 'number') {
        setFloatingPos(clampFloatingPos({ x: data.x, y: data.y }));
      }
      floatingPosLoadedRef.current = true;
    }).catch(() => {
      floatingPosLoadedRef.current = true;
    });
  }, [clampFloatingPos]);

  useEffect(() => {
    const handleResize = () => {
      setFloatingPos(prev => clampFloatingPos(prev));
    };
    window.addEventListener('resize', handleResize);
    return () => window.removeEventListener('resize', handleResize);
  }, [clampFloatingPos]);

  const handleFloatingDragStart = useCallback((e: React.PointerEvent) => {
    e.preventDefault();
    const panel = floatingPanelRef.current;
    floatingDragRef.current = {
      startX: e.clientX, startY: e.clientY,
      origX: floatingPosRef.current.x, origY: floatingPosRef.current.y,
      panelW: panel?.offsetWidth ?? 0,
      panelH: panel?.offsetHeight ?? 0,
    };
    setFloatingDragging(true);
    (e.target as HTMLElement).setPointerCapture(e.pointerId);
  }, []);

  useEffect(() => {
    if (!floatingDragging) return;
    const handleMove = (e: PointerEvent) => {
      const ref = floatingDragRef.current;
      if (!ref) return;
      let newX = ref.origX + e.clientX - ref.startX;
      let newY = ref.origY + e.clientY - ref.startY;
      newX = Math.max(0, Math.min(window.innerWidth - ref.panelW, newX));
      newY = Math.max(0, Math.min(window.innerHeight - ref.panelH, newY));
      setFloatingPos({ x: newX, y: newY });
    };
    const handleUp = () => {
      setFloatingDragging(false);
      floatingDragRef.current = null;
      saveConfig('floating-execute-pos', { x: floatingPosRef.current.x, y: floatingPosRef.current.y }).catch(() => {});
    };
    window.addEventListener('pointermove', handleMove);
    window.addEventListener('pointerup', handleUp);
    return () => {
      window.removeEventListener('pointermove', handleMove);
      window.removeEventListener('pointerup', handleUp);
    };
  }, [floatingDragging]);

  /**
   * Graph Execution Runtime:
   * Execute the project's selected graph when the Execute button is clicked.
   * Streams execution events (node starts, tokens, node completions) via SSE.
   */
  const handleExecuteProjectGraph = useCallback(async () => {
    if (!currentProject) return;
    if (!projectSettings.projectGraph) return;

    // Flush any pending project-settings save before executing
    if (saveDebounceRef.current) {
      clearTimeout(saveDebounceRef.current);
      saveDebounceRef.current = null;
    }
    if (pendingSaveRef.current) {
      try {
        await API.updateProjectSettings(currentProject, pendingSaveRef.current);
        pendingSaveRef.current = null;
      } catch (err) {
        console.warn('Failed to flush pending project settings before execute:', err);
      }
    }

    // Also ensure graphParameterValues are persisted
    try {
      await API.updateProjectSettings(currentProject, {
        ...projectSettings,
        graphParameterValues: projectSettings.graphParameterValues || {},
      });
    } catch (err) {
      console.warn('Failed to save project settings before execute:', err);
    }

    const abortController = new AbortController();
    abortRef.current = abortController;

    setLoading(true);
    setStreamingContent("");
    setStreamingReasoning("");
    activeStreamingBubbleIdRef.current = null;
    console.log("[GraphExec] START: loading=true, streaming reset");

    try {
      const stream = API.executeProjectGraphSSE({
        projectName: currentProject,
      }, abortController.signal);

      for await (const event of stream) {
        if (abortController.signal.aborted) break;
        console.log("[GraphExec] SSE event:", event.type, event.data);

        switch (event.type) {
          case "token": {
            const content = event.data?.content ?? "";
            setStreamingContent(prev => prev + content);
            // Drive a live streaming bubble so content appears immediately
            if (activeStreamingBubbleIdRef.current) {
              setBubbles(prev => {
                const idx = prev.findIndex(b => b.id === activeStreamingBubbleIdRef.current);
                if (idx === -1) return prev;
                const next = [...prev];
                next[idx] = { ...next[idx], content: next[idx].content + content };
                return next;
              });
            } else {
              const newId = `streaming-${Date.now()}`;
              activeStreamingBubbleIdRef.current = newId;
              setBubbles(prev => [...prev, {
                id: newId,
                name: event.data?.name || "AI",
                role: 'assistant',
                content,
              }]);
            }
            break;
          }
          case "reasoning": {
            const content = event.data?.content ?? "";
            setStreamingReasoning(prev => prev + content);
            break;
          }
          case "node_done": {
            setStreamingContent("");
            setStreamingReasoning("");
            // Keep the streaming bubble alive; it will be replaced by the official bubble event
            break;
          }
          case "debug_modal": {
            const rawTarget = event.data?.targetJson;
            const targetJson = typeof rawTarget === 'string'
              ? rawTarget
              : rawTarget != null
                ? JSON.stringify(rawTarget, null, 2)
                : '';
            setDebugModalData({
              info: event.data?.info ?? "",
              nodeId: event.data?.nodeId,
              nodeType: event.data?.nodeType,
              targetJson,
            });
            setDebugModalOpen(true);
            break;
          }
          case "bubble": {
            const b = event.data;
            console.log("[SSE bubble] received:", b);
            if (b) {
              setBubbles(prev => {
                const existingIdx = prev.findIndex(x => x.id === b.bubbleId);
                if (existingIdx !== -1) {
                  // Update existing bubble (live stream from BubbleNode)
                  const next = [...prev];
                  next[existingIdx] = {
                    ...next[existingIdx],
                    name: b.name || next[existingIdx].name,
                    role: b.role ?? next[existingIdx].role,
                    content: b.content || "",
                  };
                  return next;
                }

                // Create new bubble
                const next = [...prev];
                const bubbleId = b.bubbleId || Date.now().toString();
                const role = b.role ?? 'assistant';

                // If this is an assistant bubble, adopt it as the active streaming target
                // and remove any orphaned temporary streaming bubbles.
                if (role === 'assistant') {
                  activeStreamingBubbleIdRef.current = bubbleId;
                  for (let i = next.length - 1; i >= 0; i--) {
                    if (next[i].id.startsWith('streaming-')) {
                      next.splice(i, 1);
                    }
                  }
                }

                next.push({
                  id: bubbleId,
                  name: b.name || "",
                  role,
                  content: b.content || "",
                });
                console.log("[SSE bubble] bubbles state now:", next);
                return next;
              });
            }
            break;
          }
          case "project_updated": {
            const newNodeId = event.data?.newNodeId;
            if (newNodeId) {
              // ProjectInsertContextNode created a new child node — immediately
              // refresh project data so the frontend switches to it and shows
              // bubbles from the correct ancestor chain.
              console.log("[GraphExec] project_updated with newNodeId:", newNodeId, "— refreshing projectData immediately");
              API.getProject(currentProject).then(data => {
                if (data) {
                  console.log("[GraphExec] refreshed projectData, activeNodeId:", data.projectActiveNodeId);
                  setProjectData(data);
                }
              }).catch(() => {});
            }
            break;
          }
          case "message_saved": {
            // Intentionally skip mid-execution refresh to avoid overwriting live SSE bubbles.
            // A delayed refresh happens in the finally block after execution completes.
            break;
          }
          case "node_error": {
            console.error("Node error:", event.data?.error);
            break;
          }
          case "error": {
            console.error("Graph execution error:", event.data?.error);
            break;
          }
          case "done": {
            break;
          }
        }
      }

    } catch (err: any) {
      if (err?.name === "AbortError") return;
      console.error("Graph execution error:", err);
    } finally {
      console.log("[GraphExec] FINALLY, setting loading=false");
      if (abortRef.current === abortController) {
        abortRef.current = null;
      }
      setStreamingContent("");
      setStreamingReasoning("");
      setLoading(false);
      // Quick refresh to sync any async saves that finished during execution.
      // Local SSE bubbles are preserved by the merge logic above, so this won't
      // cause flicker even if it runs before all backend saves complete.
      setTimeout(() => {
        if (currentProject) {
          console.log("[GraphExec] quick refresh of project data after 300ms...");
          API.getProject(currentProject).then(data => {
            console.log("[GraphExec] quick getProject bubbles:", data?.nodes?.[data?.projectActiveNodeId ?? '']?.bubbles);
            if (data) setProjectData(data);
          }).catch(() => {});
        }
      }, 300);
    }
  }, [currentProject, projectSettings]);

  const handleSend = useCallback(async (text: string) => {
    const char = projectCharacterRef.current;
    if (!char) return;

    const abortController = new AbortController();
    abortRef.current = abortController;

    setLoading(true);
    setStreamingContent("");
    setStreamingReasoning("");
    setPendingOptions(null);

    try {
      async function refreshCharacterData(): Promise<Character | null> {
        const list = await API.listGlobalCharacters();
        setCharacters(list);
        const ctxChar = projectCharacterRef.current;
        if (!ctxChar) return null;
        const updated = list.find(c => c.id === ctxChar.id) || null;
        if (updated) setCharacter(updated);
        return updated;
      }

      const stream = API.chatSendSSE({
        projectName: '',
        nodeId: '',
        userMessage: text,
        characterId: char?.id || undefined,
        projectSettings: {
          projectFolder: char?.folder || "",
        },
      }, abortController.signal);

      let currentText = "";
      let currentReasoning = "";

      for await (const event of stream) {
        if (abortController.signal.aborted) break;

        switch (event.type) {
          case "session_created": {
            sessionIdRef.current = event.data?.sessionId ?? "";
            break;
          }
          case "token": {
            const content = event.data?.content ?? "";
            currentText += content;
            setStreamingContent(currentText);
            break;
          }
          case "reasoning": {
            const content = event.data?.content ?? "";
            currentReasoning += content;
            setStreamingReasoning(currentReasoning);
            break;
          }
          case "need_input": {
            setPendingOptions(event.data);
            break;
          }
          case "node_created": {
            await refreshCharacterData();
            break;
          }
          case "streaming_clear": {
            currentText = "";
            currentReasoning = "";
            setStreamingContent("");
            setStreamingReasoning("");
            break;
          }
          case "project_updated":
          case "message_saved": {
            await refreshCharacterData();
            break;
          }
          case "assistant_done": {
            currentText = "";
            currentReasoning = "";
            setStreamingContent("");
            setStreamingReasoning("");
            await refreshCharacterData();
            break;
          }
          case "error": {
            console.error("Chat error:", event.data?.error);
            break;
          }
          case "done": {
            break;
          }
        }
      }
    } catch (err: any) {
      if (err?.name === "AbortError") return;
      console.error("Chat error:", err);
    } finally {
      if (abortRef.current === abortController) {
        abortRef.current = null;
      }
      setStreamingContent("");
      setStreamingReasoning("");
      setLoading(false);
      setPendingOptions(null);
    }
  }, [currentProject, projectData, projectSettings]);

  const handleOptionSelect = useCallback(async (value: string) => {
    if (!sessionIdRef.current) return;
    await API.chatRespond(sessionIdRef.current, value);
    setPendingOptions(null);
  }, []);

  const handleAbort = useCallback(async () => {
    if (abortRef.current) {
      abortRef.current.abort();
      abortRef.current = null;
    }
    if (sessionIdRef.current) {
      await API.chatAbort(sessionIdRef.current);
    }
    setStreamingContent("");
    setStreamingReasoning("");
    setLoading(false);
    setPendingOptions(null);
  }, []);

  const refreshGraphs = useCallback(async () => {
    const names = await API.listGraphs();
    if (Array.isArray(names)) setGraphNames(names);
    return names;
  }, []);

  const handleCreateGraph = useCallback(async (name: string) => {
    await API.createGraph(name);
    await refreshGraphs();
    setCurrentGraph(name);
    setNewGraphModalOpen(false);
  }, [refreshGraphs]);

  const handleGraphParameterChange = useCallback(async (nodeId: string, attrName: string, value: any) => {
    if (contextMode === 'graph' && graphUpdateNodePropertyRef.current) {
      graphUpdateNodePropertyRef.current(nodeId, attrName, value);
      return;
    }
    if (!currentGraph) return;
    try {
      const data: any = await updateGraphNodeProperty(currentGraph, nodeId, attrName, value);
      if (data?.graphParameters && Array.isArray(data.graphParameters)) {
        setGraphParameters(data.graphParameters);
      }
    } catch (err) {
      console.error('Failed to update graph parameter:', err);
    }
  }, [contextMode, currentGraph]);

  const handleGraphParameterReorder = useCallback((orderedIds: string[]) => {
    if (contextMode === 'graph') {
      graphParameterReorderRef.current?.(orderedIds);
    }
  }, [contextMode]);

  const handleDeleteGraph = useCallback(async () => {
    if (!currentGraph) return;
    await API.deleteGraph(currentGraph);
    const names = await refreshGraphs();
    if (currentGraph) {
      setCurrentGraph(names.length > 0 ? names[0] : null);
      if (names.length === 0) setContextMode('project');
    }
    setDeleteGraphConfirmOpen(false);
  }, [refreshGraphs, currentGraph]);

  const handleGraphChange = useCallback((name: string) => {
    setCurrentGraph(name);
  }, []);

  const handleGraphTab = useCallback(() => {
    if (contextMode === 'graph') {
      if (graphDirty) {
        setPendingContextMode('project');
        setGraphSaveConfirmOpen(true);
      } else {
        setContextMode('project');
      }
    } else {
      setContextMode('graph');
    }
  }, [contextMode, graphDirty]);

  const handleSwitchToProject = useCallback(() => {
    if (contextMode === 'graph' && graphDirty) {
      setPendingContextMode('project');
      setGraphSaveConfirmOpen(true);
    } else {
      handleBackToProject();
    }
  }, [contextMode, graphDirty, handleBackToProject]);

  const handleSwitchToCharacter = useCallback(() => {
    if (contextMode === 'graph' && graphDirty) {
      setPendingContextMode('character');
      setGraphSaveConfirmOpen(true);
    } else {
      setContextMode('character');
    }
  }, [contextMode, graphDirty]);

  const handleGraphSaveConfirm = useCallback(() => {
    setGraphSaveConfirmOpen(false);
    if (pendingContextMode) {
      setContextMode(pendingContextMode);
      if (pendingContextMode === 'character') {
        setCharacter(null);
      }
      setPendingContextMode(null);
    }
  }, [pendingContextMode]);

  const handleGraphSaveAndSwitch = useCallback(() => {
    graphSaveRef.current?.();
    setGraphSaveConfirmOpen(false);
    if (pendingContextMode) {
      setContextMode(pendingContextMode);
      if (pendingContextMode === 'character') {
        setCharacter(null);
      }
      setPendingContextMode(null);
    }
  }, [pendingContextMode]);

  const handleGraphSaveCancel = useCallback(() => {
    setGraphSaveConfirmOpen(false);
    setPendingContextMode(null);
  }, []);

  const isProjectMode = contextMode === 'project';
  const isCharacterMode = contextMode === 'character';
  const isGraphMode = contextMode === 'graph';

  return (
    <div className="app-layout" style={themeCSSVars as React.CSSProperties}>
      <div className={'app-main' + (isGraphMode ? ' graph-mode' : '') + (rightSidebarOpen && !isGraphMode ? ' app-main-sidebar-visible' : '')}>
        <div className="app-header">
          <div className="app-header-left">
            <button
              className="sidebar-toggle-btn"
              onClick={() => setRightSidebarOpen(v => !v)}
              title={rightSidebarOpen ? "Close Workspace" : "Open Workspace"}
            >
              <SidebarIcon size={18} />
            </button>
            <span className="app-header-title">
              {isGraphMode
                ? (currentGraph ? `Graph: ${currentGraph}` : "No selected graph")
                : isCharacterMode
                  ? (character?.name || "Character Mode")
                  : (currentProject ?? "No selected project")}
            </span>
          </div>
          <div className="mode-tabs">
            <button
              className={`mode-tab ${isProjectMode ? 'active' : ''}`}
              onClick={() => { if (!isProjectMode) handleSwitchToProject(); }}
            >
              <span className="mode-tab-icon"><FolderIcon size={14} /></span>
              <span>Project</span>
            </button>
            <button
              className={`mode-tab ${isGraphMode ? 'active' : ''}`}
              onClick={handleGraphTab}
            >
              <span className="mode-tab-icon"><GraphIcon size={14} /></span>
              <span>Graph</span>
            </button>
            <button
              onClick={handleSwitchToCharacter}
              className={`mode-tab ${isCharacterMode ? 'active' : ''}`}
            >
              <span className="mode-tab-icon"><PersonIcon size={14} /></span>
              <span>Character</span>
            </button>
          </div>
          <ContextTool
            contextMode={contextMode}
            graphDirty={graphDirty}
            onGraphSave={() => graphSaveRef.current?.()}
            graphSaveStatus={graphSaveStatus}
          />
          <div className="app-header-right">
            <button className="theme-toggle-btn" onClick={() => setThemeSettingsOpen(true)} title="Theme Settings">
              <PaletteIcon size={18} />
            </button>
          </div>
        </div>

        {isGraphMode && currentGraph ? (
          <div className="app-body">
            <GraphPage
              projectName={currentGraph}
              theme={theme}
              characters={characters}
              onDirtyChange={setGraphDirty}
              onSaveStatusChange={setGraphSaveStatus}
              onSaveRef={(saveFn) => { graphSaveRef.current = saveFn; }}
              onGraphParametersChange={setGraphParameters}
              onUpdateNodePropertyRef={(fn) => { graphUpdateNodePropertyRef.current = fn; }}
              onUpdateNodePortsRef={(fn) => { graphUpdateNodePortsRef.current = fn; }}
              onGraphParameterReorderRef={(fn) => { graphParameterReorderRef.current = fn; }}
            />
          </div>
        ) : isGraphMode ? (
          <div className="app-body" style={{ display: 'flex', alignItems: 'center', justifyContent: 'center' }}>
            <div className="chat-display empty">
              <p>Select a graph from the sidebar to start editing.</p>
            </div>
          </div>
        ) : isProjectMode && !currentProject ? (
          <div className="app-body" style={{ display: 'flex', alignItems: 'center', justifyContent: 'center' }}>
            <div className="chat-display empty">
              <p>Create or select a project from the sidebar to start chatting.</p>
            </div>
          </div>
        ) : (
          <>
            <div className="app-body" ref={scrollRef}>
              {isProjectMode && bubbles.length > 0 && (
                <div className="bubbles-container">
                  {bubbles.map(b => (
                    <Bubble
                      key={b.id}
                      variant={b.role || 'assistant'}
                      name={b.name || (b.role === 'user' ? 'You' : 'AI')}
                    >
                      <div className="message-content">{b.content}</div>
                    </Bubble>
                  ))}
                </div>
              )}
              {!isProjectMode && (
                contextMessages.length > 0 || streamingContent ? (
                  <ChatDisplay
                    messages={contextMessages}
                    streamingContent={streamingContent}
                    streamingReasoning={streamingReasoning}
                    aiName="AI"
                    streamingName={isCharacterMode ? character?.name : undefined}
                    characters={characters}
                    conversationFold={false}
                    pendingOptions={pendingOptions}
                    onOptionSelect={handleOptionSelect}
                  />
                ) : (
                  <div className="chat-display empty">
                    <p>{isCharacterMode ? "Start a conversation by typing a message below." : "Select a project to begin."}</p>
                  </div>
                )
              )}
            </div>
          </>
        )}
      </div>

      {!isGraphMode && (
        <div className="app-footer">
          {isCharacterMode && character ? (
            <ChatInput
              onSend={handleSend}
              disabled={loading}
              loading={loading}
              onAbort={handleAbort}
            />
          ) : null}
        </div>
      )}

      <RightSidebar
        show={rightSidebarOpen}
        settings={projectSettings}
        characters={characters}
        currentProject={currentProject || undefined}
        projectNames={projectNames}
        projectData={projectData}
        contextMode={contextMode}
        character={character}
        onSaveSettings={handleSaveProjectSettings}
        onCharactersChange={setCharacters}
        onClose={() => setRightSidebarOpen(false)}
        onEnterCharacterContext={handleEnterCharacterContext}
        graphNames={graphNames}
        currentGraph={currentGraph}
        graphParameters={graphParameters}
        onGraphChange={handleGraphChange}
        onOpenNewGraph={() => setNewGraphModalOpen(true)}
        onOpenDeleteGraphConfirm={() => setDeleteGraphConfirmOpen(true)}
        onProjectChange={handleProjectChange}
        onOpenNewProject={() => setNewProjectModalOpen(true)}
        onOpenDeleteConfirm={() => setDeleteConfirmModalOpen(true)}
        onBackToProject={handleBackToProject}
        onActiveNodeChange={handleActiveNodeChange}
        onDeleteNode={handleDeleteNode}
        onSelectCharacterNode={handleSelectCharacterNode}
        onDeleteCharacterNode={handleDeleteCharacterNode}
        onGraphParameterChange={handleGraphParameterChange}
        onGraphParameterReorder={handleGraphParameterReorder}
      />

      <ThemeSettingsPanel
        open={themeSettingsOpen}
        theme={theme}
        onApply={handleApplyTheme}
        onClose={() => setThemeSettingsOpen(false)}
      />
      
      <NewProjectModal
        open={newProjectModalOpen}
        onClose={() => setNewProjectModalOpen(false)}
        onSubmit={handleCreateProject}
        existingNames={projectNames}
      />

      <NewProjectModal
        open={newGraphModalOpen}
        onClose={() => setNewGraphModalOpen(false)}
        onSubmit={handleCreateGraph}
        existingNames={graphNames}
        title="Create New Graph"
      />
      
      <ConfirmModal
        open={deleteConfirmModalOpen}
        onClose={() => setDeleteConfirmModalOpen(false)}
        onConfirm={() => currentProject && handleDeleteProject(currentProject)}
        title="Delete Project"
        itemName={currentProject || 'Unnamed'}
        itemType="project"
        confirmText="Delete"
        variant="danger"
      />

      <ConfirmModal
        open={deleteGraphConfirmOpen}
        onClose={() => setDeleteGraphConfirmOpen(false)}
        onConfirm={handleDeleteGraph}
        title="Delete Graph"
        itemName={currentGraph || 'Unnamed'}
        itemType="graph"
        confirmText="Delete"
        variant="danger"
      />

      <ConfirmModal
        open={graphSaveConfirmOpen}
        onClose={handleGraphSaveCancel}
        onConfirm={handleGraphSaveConfirm}
        onSecondaryAction={handleGraphSaveAndSwitch}
        secondaryActionText="Save And Switch"
        title="Unsaved Changes"
        itemName="You have unsaved changes in the graph."
        itemType="graph"
        confirmText="Switch"
        cancelText="Cancel"
        variant="danger"
      />

      <DebugModal
        open={debugModalOpen}
        onClose={() => setDebugModalOpen(false)}
        info={debugModalData.info}
        nodeId={debugModalData.nodeId}
        nodeType={debugModalData.nodeType}
        targetJson={debugModalData.targetJson}
      />

      {isProjectMode && currentProject && (
        <div
          className="floating-execute-panel"
          ref={floatingPanelRef}
          style={{ left: floatingPos.x, top: floatingPos.y }}
        >
          <div
            className="floating-execute-drag"
            onPointerDown={handleFloatingDragStart}
            title="Drag to move"
          >⠿</div>
          <button
            className={`execute-btn${loading ? ' executing' : ''}`}
            onClick={handleExecuteProjectGraph}
            disabled={loading || !projectSettings.projectGraph}
            title={projectSettings.projectGraph ? "Execute Project Graph" : "No graph selected for this project"}
          >
            {loading ? "◌" : "▶"}
          </button>
        </div>
      )}
    </div>
  );
}
