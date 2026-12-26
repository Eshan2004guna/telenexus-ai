import { Activity, X } from "lucide-react";

import { NavLink } from "react-router-dom";

import { useAuth } from "../../auth/AuthContext";

import {
  getVisibleNavigationGroups,
} from "./navigation";

interface SidebarProps {
  mobileOpen: boolean;
  onClose: () => void;
}

export default function Sidebar({
  mobileOpen,
  onClose,
}: SidebarProps) {
  const { user } = useAuth();

  const visibleGroups =
    getVisibleNavigationGroups(
      user?.roles ?? [],
    );

  return (
    <aside
      id="app-sidebar"
      className={`sidebar ${mobileOpen ? "mobile-open" : ""}`}
    >
      <div className="sidebar-brand">
        <NavLink
          to="/overview"
          className="brand-link"
          aria-label="TeleNexus AI home"
          onClick={onClose}
        >
          <div className="brand-icon">
            <Activity size={23} />
          </div>

          <span className="brand-name">
            TeleNexus <span>AI</span>
          </span>
        </NavLink>

        <button
          className="icon-button mobile-close"
          onClick={onClose}
          aria-label="Close navigation"
        >
          <X size={20} />
        </button>
      </div>

      <nav
        className="sidebar-navigation"
        aria-label="Main navigation"
      >
        {visibleGroups.map((group) => (
          <div
            className="nav-group"
            key={group.title}
          >
            <h2 className="nav-group-title">
              {group.title}
            </h2>

            {group.items.map((item) => {
              const Icon = item.icon;

              return (
                <NavLink
                  key={item.path}
                  to={item.path}
                  title={item.label}
                  aria-label={item.label}
                  onClick={onClose}
                  className={({ isActive }) =>
                    `nav-item ${isActive ? "active" : ""}`
                  }
                >
                  <Icon
                    size={19}
                    strokeWidth={1.8}
                  />

                  <span className="nav-label">
                    {item.label}
                  </span>
                </NavLink>
              );
            })}
          </div>
        ))}
      </nav>

      <div className="sidebar-footer">
        <div className="environment-card">
          <span className="environment-dot" />

          <div className="environment-text">
            <strong>Simulation Mode</strong>

            <small>Local environment</small>
          </div>
        </div>
      </div>
    </aside>
  );
}