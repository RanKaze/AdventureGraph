import { useCallback, useEffect, useRef, useState } from 'react';

export interface ITreeNode {
  id: string;
  parentId?: string | null;
  label?: string;
  createdAt?: number;
  messages: { id: string }[];
}

interface TreeCanvasItem {
  node: ITreeNode;
  x: number;
  y: number;
  depth: number;
}

interface TreeCanvasProps {
  nodes: Record<string, ITreeNode>;
  rootId: string;
  activeId: string;
  headerText: string;
  onSelectNode: (nodeId: string) => void;
  onDeleteNode?: (nodeId: string) => void;
}

function computeTreeLayout(nodes: Record<string, ITreeNode>, rootId: string): Map<string, { x: number; y: number; depth: number }> {
  const depthMap = new Map<string, number>();
  for (const [id, node] of Object.entries(nodes)) {
    let depth = 0;
    let pid: string | null | undefined = node.parentId;
    while (pid) {
      depth++;
      pid = nodes[pid]?.parentId ?? null;
    }
    depthMap.set(id, depth);
  }

  const childrenMap = new Map<string, string[]>();
  for (const [id, node] of Object.entries(nodes)) {
    if (node.parentId) {
      if (!childrenMap.has(node.parentId)) {
        childrenMap.set(node.parentId, []);
      }
      childrenMap.get(node.parentId)!.push(id);
    }
  }
  for (const [, list] of childrenMap) {
    list.sort((a, b) => Number(nodes[a].createdAt) - Number(nodes[b].createdAt));
  }

  const maxDepth = Math.max(...depthMap.values(), 0);
  const levels: string[][] = [];
  for (let d = 0; d <= maxDepth; d++) {
    levels[d] = [];
  }

  const visited = new Set<string>();
  const queue: string[] = [rootId];
  visited.add(rootId);

  while (queue.length > 0) {
    const nodeId = queue.shift()!;
    const d = depthMap.get(nodeId)!;
    levels[d].push(nodeId);

    const childList = childrenMap.get(nodeId);
    if (childList) {
      for (const child of childList) {
        if (!visited.has(child)) {
          visited.add(child);
          queue.push(child);
        }
      }
    }
  }

  const result = new Map<string, { x: number; y: number; depth: number }>();
  for (let d = 0; d <= maxDepth; d++) {
    for (let i = 0; i < levels[d].length; i++) {
      result.set(levels[d][i], { x: i, y: d, depth: d });
    }
  }

  return result;
}

const colSpacing = 35;
const rowHeight = 32;
const nodeHeight = 32;
const circleRadius = 6;
const hitRadius = 10;
const lineGap = circleRadius + 2;

function linePoints(parent: { x: number; y: number }, child: { x: number; y: number }) {
  const px = parent.x + 10;
  const py = parent.y + nodeHeight / 2;
  const cx = child.x + 10;
  const cy = child.y + nodeHeight / 2;
  const dx = cx - px;
  const dy = cy - py;
  const len = Math.sqrt(dx * dx + dy * dy);
  if (len < 0.001) return { x1: px, y1: py, x2: cx, y2: cy };
  const ux = dx / len;
  const uy = dy / len;
  return {
    x1: px + ux * lineGap,
    y1: py + uy * lineGap,
    x2: cx - ux * lineGap,
    y2: cy - uy * lineGap,
  };
}

function getCSSVar(name: string): string {
  return getComputedStyle(document.documentElement).getPropertyValue(name).trim() || '';
}

function getThemeColors() {
  const primary = getCSSVar('--primary') || '#00d4ff';
  const textMuted = getCSSVar('--text-muted') || 'rgba(255,255,255,0.4)';
  const border = getCSSVar('--border') || 'rgba(255,255,255,0.08)';
  const bg = getCSSVar('--bg') || '#070709';
  return {
    lineColor: border,
    highlightLineColor: primary,
    circleColor: textMuted,
    activeColor: primary,
    highlightNodeColor: primary,
    hoverColor: '#ffffff',
    nodeBg: bg,
  };
}

export default function TreeCanvas({ nodes, rootId, activeId, headerText, onSelectNode, onDeleteNode }: TreeCanvasProps) {
  const canvasRef = useRef<HTMLCanvasElement>(null);
  const treeItemsRef = useRef<TreeCanvasItem[]>([]);
  const hoveredNodeRef = useRef<string | null>(null);
  const [tooltipVisible, setTooltipVisible] = useState(false);
  const [tooltipText, setTooltipText] = useState("");
  const [tooltipX, setTooltipX] = useState(0);
  const [tooltipY, setTooltipY] = useState(0);

  const buildTreeItems = useCallback((nodes: Record<string, ITreeNode>, rootId: string): TreeCanvasItem[] => {
    const items: TreeCanvasItem[] = [];
    const layout = computeTreeLayout(nodes, rootId);

    layout.forEach((pos, nodeId) => {
      const node = nodes[nodeId];
      if (!node) return;

      items.push({
        node,
        x: pos.x * colSpacing,
        y: pos.y * rowHeight,
        depth: pos.depth,
      });
    });

    return items;
  }, []);

  const hitTest = useCallback((x: number, y: number): TreeCanvasItem | null => {
    for (const item of treeItemsRef.current) {
      const centerX = item.x + 10;
      const centerY = item.y + nodeHeight / 2;
      const dx = x - centerX;
      const dy = y - centerY;
      if (Math.sqrt(dx * dx + dy * dy) <= hitRadius) {
        return item;
      }
    }
    return null;
  }, []);

  const drawTree = useCallback(() => {
    const canvas = canvasRef.current;
    if (!canvas) return;

    const ctx = canvas.getContext('2d');
    if (!ctx) return;

    const dpr = window.devicePixelRatio || 1;
    const rect = canvas.getBoundingClientRect();
    const width = rect.width || 280;
    const height = parseInt(canvas.style.height) || 100;

    canvas.width = width * dpr;
    canvas.height = height * dpr;
    ctx.scale(dpr, dpr);
    ctx.clearRect(0, 0, width, height);

    const nodeMap = new Map(treeItemsRef.current.map(item => [item.node.id, item]));

    const highlightedIds = new Set<string>();
    if (activeId && nodeMap.has(activeId)) {
      let currentId: string | null = activeId;
      while (currentId) {
        highlightedIds.add(currentId);
        const item = nodeMap.get(currentId);
        currentId = item?.node.parentId ?? null;
      }

      const queue = [activeId];
      while (queue.length > 0) {
        const id = queue.shift()!;
        for (const [otherId, otherItem] of nodeMap) {
          if (otherItem.node.parentId === id && !highlightedIds.has(otherId)) {
            highlightedIds.add(otherId);
            queue.push(otherId);
          }
        }
      }
    }

    const tc = getThemeColors();

    ctx.beginPath();
    ctx.strokeStyle = tc.lineColor;
    ctx.lineWidth = 2;

    treeItemsRef.current.forEach(item => {
      if (item.node.parentId) {
        const parent = nodeMap.get(item.node.parentId);
        if (parent) {
          const isHighlighted = highlightedIds.has(item.node.id) && highlightedIds.has(item.node.parentId);
          if (!isHighlighted) {
            const pts = linePoints(parent, item);
            ctx.moveTo(pts.x1, pts.y1);
            ctx.lineTo(pts.x2, pts.y2);
          }
        }
      }
    });

    ctx.stroke();

    ctx.beginPath();
    ctx.strokeStyle = tc.highlightLineColor;
    ctx.lineWidth = 2.5;

    treeItemsRef.current.forEach(item => {
      if (item.node.parentId) {
        const parent = nodeMap.get(item.node.parentId);
        if (parent) {
          const isHighlighted = highlightedIds.has(item.node.id) && highlightedIds.has(item.node.parentId);
          if (isHighlighted) {
            const pts = linePoints(parent, item);
            ctx.moveTo(pts.x1, pts.y1);
            ctx.lineTo(pts.x2, pts.y2);
          }
        }
      }
    });

    ctx.stroke();

    treeItemsRef.current.forEach(item => {
      const { node, x, y } = item;
      const isActive = node.id === activeId;
      const isHovered = node.id === hoveredNodeRef.current;
      const isHighlighted = highlightedIds.has(node.id) && !isActive;

      const centerX = x + 10;
      const centerY = y + nodeHeight / 2;

      if (isActive) {
        ctx.beginPath();
        ctx.arc(centerX, centerY, circleRadius + 4, 0, Math.PI * 2);
        ctx.fillStyle = tc.activeColor + '33';
        ctx.fill();

        ctx.beginPath();
        ctx.arc(centerX, centerY, circleRadius, 0, Math.PI * 2);
        ctx.fillStyle = tc.activeColor;
        ctx.fill();
        ctx.strokeStyle = tc.activeColor;
        ctx.lineWidth = 2;
        ctx.stroke();
      } else if (isHighlighted) {
        ctx.beginPath();
        ctx.arc(centerX, centerY, circleRadius, 0, Math.PI * 2);
        ctx.fillStyle = tc.highlightNodeColor + '44';
        ctx.fill();
        ctx.strokeStyle = tc.activeColor;
        ctx.lineWidth = 2;
        ctx.stroke();
      } else {
        ctx.beginPath();
        ctx.arc(centerX, centerY, circleRadius, 0, Math.PI * 2);
        ctx.fillStyle = tc.nodeBg;
        ctx.fill();
        ctx.strokeStyle = isHovered ? tc.hoverColor : tc.circleColor;
        ctx.lineWidth = 2;
        ctx.stroke();
      }
    });
  }, [activeId]);

  const handleCanvasClick = useCallback((e: React.MouseEvent<HTMLCanvasElement>) => {
    const canvas = canvasRef.current;
    if (!canvas) return;

    const rect = canvas.getBoundingClientRect();
    const x = e.clientX - rect.left;
    const y = e.clientY - rect.top;
    const found = hitTest(x, y);

    if (found) {
      onSelectNode(found.node.id);
    }
  }, [onSelectNode, hitTest]);

  const handleContextMenu = useCallback((e: React.MouseEvent<HTMLCanvasElement>) => {
    if (!onDeleteNode) return;
    e.preventDefault();
    const canvas = canvasRef.current;
    if (!canvas) return;

    const rect = canvas.getBoundingClientRect();
    const x = e.clientX - rect.left;
    const y = e.clientY - rect.top;
    const found = hitTest(x, y);

    if (found && found.node.id !== rootId) {
      onDeleteNode(found.node.id);
    }
  }, [onDeleteNode, rootId, hitTest]);

  const handleCanvasMove = useCallback((e: React.MouseEvent<HTMLCanvasElement>) => {
    const canvas = canvasRef.current;
    if (!canvas) return;

    const rect = canvas.getBoundingClientRect();
    const x = e.clientX - rect.left;
    const y = e.clientY - rect.top;
    const found = hitTest(x, y);

    if (found && found.node.id !== hoveredNodeRef.current) {
      hoveredNodeRef.current = found.node.id;
      drawTree();
    } else if (!found && hoveredNodeRef.current) {
      hoveredNodeRef.current = null;
      drawTree();
    }

    if (found) {
      setTooltipText(found.node.label || '');
      setTooltipX(e.clientX - rect.left + 16);
      setTooltipY(e.clientY - rect.top - 28);
      setTooltipVisible(true);
    } else {
      setTooltipVisible(false);
    }

    canvas.style.cursor = found ? 'pointer' : 'default';
  }, [drawTree, hitTest]);

  const handleCanvasLeave = useCallback(() => {
    if (hoveredNodeRef.current !== null) {
      hoveredNodeRef.current = null;
      drawTree();
    }
    setTooltipVisible(false);
  }, [drawTree]);

  useEffect(() => {
    treeItemsRef.current = buildTreeItems(nodes, rootId);
    const canvas = canvasRef.current;
    if (canvas) {
      let maxY = 0;
      treeItemsRef.current.forEach(item => {
        if (item.y > maxY) maxY = item.y;
      });
      canvas.style.height = (maxY + 50) + 'px';
      requestAnimationFrame(() => {
        drawTree();
      });
    }
  }, [nodes, rootId, buildTreeItems, drawTree]);

  useEffect(() => {
    const handleResize = () => drawTree();
    window.addEventListener('resize', handleResize);
    return () => window.removeEventListener('resize', handleResize);
  }, [drawTree]);

  return (
    <div className="sidebar-tree-section">
      <div className="sidebar-tree-header">
        <h3>{headerText}</h3>
      </div>
      <div className="sidebar-tree-canvas">
        <canvas
          ref={canvasRef}
          onClick={handleCanvasClick}
          onContextMenu={handleContextMenu}
          onMouseMove={handleCanvasMove}
          onMouseLeave={handleCanvasLeave}
        />
        <div
          className={`tree-tooltip ${tooltipVisible ? 'visible' : ''}`}
          style={{
            left: tooltipX,
            top: tooltipY,
          }}
        >
          {tooltipText}
        </div>
      </div>
    </div>
  );
}
