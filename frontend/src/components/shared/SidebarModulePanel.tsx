interface SidebarModulePanelProps {
  title?: string;
  children: React.ReactNode;
}

export default function SidebarModulePanel({ title, children }: SidebarModulePanelProps) {
  return (
    <div className="sidebar-module-panel">
      {title && <div className="sidebar-module-panel-header">{title}</div>}
      {children}
    </div>
  );
}
