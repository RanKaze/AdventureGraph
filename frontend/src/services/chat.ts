import { api } from './api';

export function testConnection(config: { url: string; key: string; model: string }) {
  return api("/api/chat/test", {
    method: "POST",
    body: JSON.stringify(config),
  });
}

export async function* chatSendSSE(req: {
  projectName: string;
  nodeId: string;
  userMessage: string;
  projectSettings: Record<string, any>;
  characterId?: string;
  anchorNodeId?: string;
}, signal?: AbortSignal): AsyncGenerator<any> {
  const response = await fetch(`http://localhost:19784/api/chat/send`, {
    method: "POST",
    headers: { "Content-Type": "application/json" },
    body: JSON.stringify(req),
    signal,
  });

  if (!response.ok) {
    throw new Error(`Chat request failed: ${response.statusText}`);
  }

  const reader = response.body!.getReader();
  const decoder = new TextDecoder();
  let buffer = "";

  while (true) {
    const { done, value } = await reader.read();
    if (done) break;

    buffer += decoder.decode(value, { stream: true });
    const lines = buffer.split("\n");
    buffer = lines.pop() || "";

    let eventType = "";
    for (const line of lines) {
      if (line.startsWith("event: ")) {
        eventType = line.substring(7).trim();
      } else if (line.startsWith("data: ")) {
        const data = line.substring(6);
        if (eventType === "message") {
          try {
            yield JSON.parse(data);
          } catch { }
        } else if (eventType === "done") {
          yield { type: "done" };
        } else if (eventType === "error") {
          try {
            const errData = JSON.parse(data);
            yield { type: "error", data: errData };
          } catch { }
        }
        eventType = "";
      }
    }
  }
}

export async function chatRespond(sessionId: string, value: string) {
  return api("/api/chat/respond", {
    method: "POST",
    body: JSON.stringify({ sessionId, value }),
  });
}

export async function chatAbort(sessionId: string) {
  return api("/api/chat/abort", {
    method: "POST",
    body: JSON.stringify({ sessionId }),
  });
}

/**
 * Graph Execution Runtime:
 * Execute the project's selected graph with SSE streaming output.
 */
export async function* executeProjectGraphSSE(req: {
  projectName: string;
}, signal?: AbortSignal): AsyncGenerator<any> {
  const response = await fetch(`http://localhost:19784/api/projects/${encodeURIComponent(req.projectName)}/execute`, {
    method: "POST",
    headers: { "Content-Type": "application/json" },
    body: JSON.stringify({}),
    signal,
  });

  if (!response.ok) {
    throw new Error(`Graph execution request failed: ${response.statusText}`);
  }

  const reader = response.body!.getReader();
  const decoder = new TextDecoder();
  let buffer = "";

  while (true) {
    const { done, value } = await reader.read();
    if (done) break;

    buffer += decoder.decode(value, { stream: true });
    const lines = buffer.split("\n");
    buffer = lines.pop() || "";

    let eventType = "";
    for (const line of lines) {
      if (line.startsWith("event: ")) {
        eventType = line.substring(7).trim();
      } else if (line.startsWith("data: ")) {
        const data = line.substring(6);
        if (eventType === "message") {
          try {
            yield JSON.parse(data);
          } catch { }
        } else if (eventType === "done") {
          yield { type: "done" };
        } else if (eventType === "error") {
          try {
            const errData = JSON.parse(data);
            yield { type: "error", data: errData };
          } catch { }
        }
        eventType = "";
      }
    }
  }
}
