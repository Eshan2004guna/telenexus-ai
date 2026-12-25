import {
  LayoutDashboard,
  Map,
  Network,
  RadioTower,
  TriangleAlert,
  ClipboardList,
  Sparkles,
  ChartLine,
  MessageSquare,
  ChartColumn,
  Users,
  Settings,
} from "lucide-react";

import type { LucideIcon } from "lucide-react";

export interface NavigationItem {
  label: string;
  path: string;
  icon: LucideIcon;
}

export interface NavigationGroup {
  title: string;
  items: NavigationItem[];
}

export const navigationGroups: NavigationGroup[] = [
  {
    title: "Operations",
    items: [
      { label: "Overview", path: "/overview", icon: LayoutDashboard },
      { label: "Live Network Map", path: "/map", icon: Map },
      { label: "Network Topology", path: "/topology", icon: Network },
      { label: "Infrastructure", path: "/infrastructure", icon: RadioTower },
      { label: "Incidents", path: "/incidents", icon: TriangleAlert },
      { label: "Work Orders", path: "/work-orders", icon: ClipboardList },
    ],
  },
  {
    title: "Intelligence",
    items: [
      { label: "AI Intelligence", path: "/intelligence", icon: Sparkles },
      { label: "Predictive Analytics", path: "/predictive", icon: ChartLine },
      { label: "AI Copilot", path: "/copilot", icon: MessageSquare },
    ],
  },
  {
    title: "Administration",
    items: [
      { label: "Reports & Analytics", path: "/reports", icon: ChartColumn },
      { label: "User Management", path: "/users", icon: Users },
      { label: "Settings", path: "/settings", icon: Settings },
    ],
  },
];