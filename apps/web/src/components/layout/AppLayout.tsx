import { useEffect, useState } from "react";
import { Outlet } from "react-router-dom";
import Sidebar from "./Sidebar";
import Header from "./Header";
import { useWorkspacePreferences } from "../../settings/useWorkspacePreferences";
import "../../styles/settings.css";

export default function AppLayout() {
  const { preferences, update } = useWorkspacePreferences();
  const collapsed = preferences.sidebarCollapsed;
  const [mobileOpen, setMobileOpen] = useState(false);

  useEffect(() => {
    const handleKeyDown = (event: KeyboardEvent) => {
      if (event.key === "Escape") {
        setMobileOpen(false);
      }
    };

    window.addEventListener("keydown", handleKeyDown);

    return () => {
      window.removeEventListener("keydown", handleKeyDown);
    };
  }, []);

  return (
    <div className={`app-shell ${collapsed ? "is-collapsed" : ""} ${preferences.reducedMotion ? "reduce-motion" : ""}`}>
      <Sidebar
        mobileOpen={mobileOpen}
        onClose={() => setMobileOpen(false)}
      />

      {mobileOpen && (
        <button
          className="mobile-overlay"
          aria-label="Close navigation"
          onClick={() => setMobileOpen(false)}
        />
      )}

      <div className="app-workspace">
        <Header
          collapsed={collapsed}
          mobileOpen={mobileOpen}
          onToggleSidebar={() => update({ sidebarCollapsed: !collapsed })}
          onOpenMobile={() => setMobileOpen(true)}
        />

        <main className="app-content">
          <Outlet />
        </main>

        <footer className="app-footer">
          <span>TeleNexus AI</span>
          <span>Simulation data · No live network connected</span>
        </footer>
      </div>
    </div>
  );
}