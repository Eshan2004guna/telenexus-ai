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

import DashboardPage from "./pages/DashboardPage";
import InfrastructurePage from "./pages/InfrastructurePage";
import NetworkMapPage from "./pages/NetworkMapPage";
import ModulePage from "./pages/ModulePage";
import LoginPage from "./pages/LoginPage";
import AccessDeniedPage from "./pages/AccessDeniedPage";
import UserManagementPage from "./pages/UserManagementPage";
import NetworkMonitoringPage from "./pages/NetworkMonitoringPage";
import IncidentsPage from "./pages/IncidentsPage";
import WorkOrdersPage from "./pages/WorkOrdersPage";
import NetworkIntelligencePage from "./pages/NetworkIntelligencePage";
import PredictiveAnalyticsPage from "./pages/PredictiveAnalyticsPage";
import CopilotPage from "./pages/CopilotPage";
import ReportsPage from "./pages/ReportsPage";
import SettingsPage from "./pages/SettingsPage";
import { useWorkspacePreferences } from "./settings/useWorkspacePreferences";

import "./App.css";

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

  return renderPage(
    item.path,
    item.label,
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