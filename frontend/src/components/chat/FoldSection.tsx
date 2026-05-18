import { useState, type ReactNode } from 'react';

interface FoldSectionProps {
  label: string;
  defaultFolded?: boolean;
  children: ReactNode;
}

export default function FoldSection({ label, defaultFolded, children }: FoldSectionProps) {
  const [open, setOpen] = useState(() => !defaultFolded);

  return (
    <div className="fold-section">
      <div className="fold-header" onClick={() => setOpen(v => !v)}>
        <span className={'fold-arrow' + (open ? ' open' : '')}>▶</span>
        <span className="fold-label">{label}</span>
      </div>
      {open && children}
    </div>
  );
}
