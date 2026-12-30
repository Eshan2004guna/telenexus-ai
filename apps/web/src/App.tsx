import { Component, lazy, Suspense, type ReactNode } from "react";
import {
  BrowserRouter,
  Navigate,
  Outlet,
  Route,
  Routes,
  useLocation,
} from "react-router-dom";

import AppLayout from "./components/layout/AppLayout";

import {
  navigationGroups,
  canAccessNavigationItem,
} from "./components/layout/navigation";

import type {
  NavigationItem,
} from "./components/layout/navigation";

import AuthProvider from "./auth/AuthProvider";

import { useAuth } from "./auth/AuthContext";

import ModulePage from "./pages/ModulePage";
import LoginPage from "./pages/LoginPage";
import AccessDeniedPage from "./pages/AccessDeniedPage";
import { useWorkspacePreferences } from "./settings/useWorkspacePreferences";

import "./App.css";

const DashboardPage = lazy(() => import("./pages/DashboardPage"));
const InfrastructurePage = lazy(() => import("./pages/InfrastructurePage"));
const NetworkMapPage = lazy(() => import("./pages/NetworkMapPage"));
const UserManagementPage = lazy(() => import("./pages/UserManagementPage"));
const NetworkMonitoringPage = lazy(() => import("./pages/NetworkMonitoringPage"));
const IncidentsPage = lazy(() => import("./pages/IncidentsPage"));
const WorkOrdersPage = lazy(() => import("./pages/WorkOrdersPage"));
const NetworkIntelligencePage = lazy(() => import("./pages/NetworkIntelligencePage"));
const PredictiveAnalyticsPage = lazy(() => import("./pages/PredictiveAnalyticsPage"));
const CopilotPage = lazy(() => import("./pages/CopilotPage"));
const ReportsPage = lazy(() => import("./pages/ReportsPage"));
const SettingsPage = lazy(() => import("./pages/SettingsPage"));

class WorkspacePageBoundary extends Component<
  { children: ReactNode },
  { failed: boolean }
> {
  state = { failed: false };

  static getDerivedStateFromError() {
    return { failed: true };
  }

  render() {
    if (this.state.failed) {
      return (
        <section className="route-feedback" role="alert">
          <h2>Unable to open this workspace</h2>
          <p>Try another page or reload the application. Reloading requires you to sign in again.</p>
          <button type="button" onClick={() => window.location.reload()}>
            Reload application
          </button>
        </section>
      );
    }
    return this.props.children;
  }
}


const descriptions: Record<string, string> = {
  "/overview":
    "Monitor network health and infrastructure.",

  "/map":
    "Explore cell tower locations across Sri Lanka.",

  "/topology":
    "Visualize network connections and dependencies.",

  "/infrastructure":
    "Manage cell towers and equipment.",

  "/incidents":
    "Investigate and resolve network incidents.",

  "/work-orders":
    "Coordinate maintenance assignments.",

  "/intelligence":
    "Explore AI-powered network recommendations.",

  "/predictive":
    "Analyze forecasts and potential network risks.",

  "/copilot":
    "Investigate network conditions with AI assistance.",

  "/reports":
    "Analyze operational performance.",

  "/users":
    "Manage user accounts, roles and permissions.",

  "/settings":
    "Configure workspace preferences.",
};

function renderPage(
  path: string,
  label: string,
) {
  switch (path) {
    case "/overview":
      return <DashboardPage />;

    case "/infrastructure":
      return <InfrastructurePage />;

    case "/map":
      return <NetworkMapPage />;

    case "/users":
      return <UserManagementPage />;

    case "/topology":
      return <NetworkMonitoringPage />;

    case "/incidents":
      return <IncidentsPage />;

    case "/work-orders":
      return <WorkOrdersPage />;
    case "/intelligence":
      return <NetworkIntelligencePage />;
    case "/predictive":
      return <PredictiveAnalyticsPage />;
    case "/copilot":
      return <CopilotPage />;
    case "/reports":
      return <ReportsPage />;
    case "/settings":
      return <SettingsPage />;

    default:
      return (
        <ModulePage
          title={label}
          description={
            descriptions[path] ?? ""
          }
        />
      );
  }
}

function RequireAuth() {
  const { isAuthenticated } = useAuth();

  const location = useLocation();

  if (!isAuthenticated) {
    return (
      <Navigate
        to="/login"
        replace
        state={{
          from: location.pathname,
        }}
      />
    );
  }

  return <Outlet />;
}

interface ProtectedModuleProps {
  item: NavigationItem;
}

function ProtectedModule({
  item,
}: ProtectedModuleProps) {
  const { user } = useAuth();

  if (
    !user ||
    !canAccessNavigationItem(
      item,
      user.roles,
    )
  ) {
    return <AccessDeniedPage />;
  }

  return (
    <WorkspacePageBoundary key={item.path}>
      <Suspense fallback={<div className="route-feedback" role="status" aria-live="polite">Loading workspace…</div>}>
        {renderPage(item.path, item.label)}
      </Suspense>
    </WorkspacePageBoundary>
  );
}

function WorkspaceHome() {
  const { preferences } = useWorkspacePreferences();
  return <Navigate to={preferences.landingPath} replace />;
}

export default function App() {
  return (
    <AuthProvider>
      <BrowserRouter>
        <Routes>
          <Route
            path="/login"
            element={<LoginPage />}
          />

          <Route element={<RequireAuth />}>
            <Route element={<AppLayout />}>
              <Route
                index
                element={<WorkspaceHome />}
              />

              {navigationGroups.flatMap((group) =>
                group.items.map((item) => (
                  <Route
                    key={item.path}
                    path={item.path}
                    element={
                      <ProtectedModule
                        item={item}
                      />
                    }
                  />
                )),
              )}

              <Route
                path="*"
                element={
                  <Navigate
                    to="/overview"
                    replace
                  />
                }
              />
            </Route>
          </Route>
        </Routes>
      </BrowserRouter>
    </AuthProvider>
  );
}