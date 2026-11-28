import type { RouteObject } from "react-router";
import { lazyNamed } from "@/shared/lib/lazyNamed";

// 12.B1: each page loads on first visit (its own chunk).
const DashboardPage = lazyNamed(() => import("./pages/DashboardPage"), "DashboardPage");

/** The home screen inside the authenticated app shell. */
export const dashboardRoute: RouteObject = { index: true, path: "/", element: <DashboardPage /> };
