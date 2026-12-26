import {
  ChevronRight,
  Menu,
  PanelLeftClose,
  PanelLeftOpen,
} from "lucide-react";

import { useLocation } from "react-router-dom";

import { navigationGroups } from "./navigation";

import AccountMenu from "./AccountMenu";

interface HeaderProps {
  collapsed: boolean;
  mobileOpen: boolean;
  onToggleSidebar: () => void;
  onOpenMobile: () => void;
}

export default function Header({
  collapsed,
  mobileOpen,
  onToggleSidebar,
  onOpenMobile,
}: HeaderProps) {
  const location = useLocation();

  const activeGroup = navigationGroups.find((group) =>
    group.items.some(
      (item) => item.path === location.pathname,
    ),
  );

  const activePage = activeGroup?.items.find(
    (item) => item.path === location.pathname,
  );

  return (
    <header className="app-header">
      <div className="header-left">
        <button
          className="icon-button desktop-toggle"
          onClick={onToggleSidebar}
          aria-label={
            collapsed
              ? "Expand sidebar"
              : "Collapse sidebar"
          }
          aria-expanded={!collapsed}
          aria-controls="app-sidebar"
        >
          {collapsed ? (
            <PanelLeftOpen size={20} />
          ) : (
            <PanelLeftClose size={20} />
          )}
        </button>

        <button
          className="icon-button mobile-toggle"
          onClick={onOpenMobile}
          aria-label="Open navigation"
          aria-expanded={mobileOpen}
          aria-controls="app-sidebar"
        >
          <Menu size={22} />
        </button>

        <div className="header-divider" />

        <div className="breadcrumb">
          <span>
            {activeGroup?.title ?? "Workspace"}
          </span>

          <ChevronRight size={15} />

          <strong>
            {activePage?.label ?? "Overview"}
          </strong>
        </div>
      </div>

      <div className="header-right">
        <div className="workspace-badge">
          <span className="workspace-dot" />

          Development
        </div>

        <div className="header-divider" />

        <AccountMenu />
      </div>
    </header>
  );
}