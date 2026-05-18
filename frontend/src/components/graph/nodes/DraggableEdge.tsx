import { BaseEdge, getBezierPath, type EdgeProps } from '@xyflow/react';

export default function DraggableEdge({
  id,
  sourceX,
  sourceY,
  targetX,
  targetY,
  sourcePosition,
  targetPosition,
  selected,
  data,
}: EdgeProps) {
  const [edgePath] = getBezierPath({
    sourceX,
    sourceY,
    sourcePosition,
    targetX,
    targetY,
    targetPosition,
  });

  const sourceColor = (data?.sourceColor as string) || '#555';
  const targetColor = (data?.targetColor as string) || '#555';
  const sameColor = sourceColor.toLowerCase() === targetColor.toLowerCase();

  const gradientId = `edge-gradient-${id}`;

  return (
    <>
      {!sameColor && (
        <defs>
          <linearGradient
            id={gradientId}
            gradientUnits="userSpaceOnUse"
            x1={sourceX}
            y1={sourceY}
            x2={targetX}
            y2={targetY}
          >
            <stop offset="0%" stopColor={sourceColor} />
            <stop offset="100%" stopColor={targetColor} />
          </linearGradient>
        </defs>
      )}
      <BaseEdge
        id={id}
        path={edgePath}
        interactionWidth={40}
        style={{
          stroke: selected ? '#4fc3f7' : (sameColor ? sourceColor : `url(#${gradientId})`),
          strokeWidth: selected ? 2.5 : 1.5,
        }}
      />
    </>
  );
}
