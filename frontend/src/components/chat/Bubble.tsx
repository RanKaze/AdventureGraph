import type { ReactNode } from 'react';

interface BubbleProps {
  variant: 'user' | 'assistant' | 'tool' | 'streaming';
  name: string;
  children?: ReactNode;
  className?: string;
  extra?: ReactNode;
}

export default function Bubble({
  variant,
  name,
  children,
  className,
  extra,
}: BubbleProps) {
  const classes = ['message', variant, className].filter(Boolean).join(' ');

  return (
    <div className={classes}>
      <div className="message-role">
        {name}
        {extra}
      </div>
      {children}
    </div>
  );
}
