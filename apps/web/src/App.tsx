import {
  BrowserRouter,
  Navigate,
  Route,
  Routes,
} from "react-router-dom";

import AppLayout from "./components/layout/AppLayout";
import { navigationGroups } from "./components/layout/navigation";

import DashboardPage from "./pages/DashboardPage";
import InfrastructurePage from "./pages/InfrastructurePage";
import NetworkMapPage from "./pages/NetworkMapPage";
import ModulePage from "./pages/ModulePage";

import "./App.css";

const descriptions: Record<string, string> = {
  "/overview": "Monitor network health and infrastructure.",
  "/map": "Explore cell tower locations across Sri Lanka.",
  "/topology": "Visualize network connections and dependencies.",
  "/infrastructure": "Manage cell towers and equipment.",
  "/incidents": "Investigate and resolve network incidents.",
  "/work-orders": "Coordinate maintenance assignments.",
  "/intelligence": "Explore AI-powered network recommendations.",
  "/predictive": "Analyze forecasts and potential network risks.",
  "/copilot": "Investigate network conditions with AI assistance.",
  "/reports": "Analyze operational performance.",
  "/users": "Manage user accounts, roles and permissions.",
  "/settings": "Configure workspace preferences.",
};

function renderPage(path: string, label: string) {
  switch (path) {
    case "/overview":
      return <DashboardPage />;

    case "/infrastructure":
      return <InfrastructurePage />;

    case "/map":
      return <NetworkMapPage />;

    default:
      return (
        <ModulePage
          title={label}
          description={descriptions[path] ?? ""}
        />
      );
  }
}

export default function App() {
  return (
    <BrowserRouter>
      <Routes>
        <Route element={<AppLayout />}>
          <Route
            index
            element={<Navigate to="/overview" replace />}
          />

          {navigationGroups.flatMap((group) =>
            group.items.map((item) => (
              <Route
                key={item.path}
                path={item.path}
                element={renderPage(item.path, item.label)}
              />
            )),
          )}

          <Route
            path="*"
            element={<Navigate to="/overview" replace />}
          />
        </Route>
      </Routes>
    </BrowserRouter>
  );
}