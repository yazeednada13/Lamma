import type { RouteObject } from "react-router";
import { lazyNamed } from "@/shared/lib/lazyNamed";

// 12.B1: each page loads on first visit (its own chunk).
const ProfitLossPage = lazyNamed(() => import("./pages/ProfitLossPage"), "ProfitLossPage");
const ReportsHubPage = lazyNamed(() => import("./pages/ReportsHubPage"), "ReportsHubPage");
const SalesReportPage = lazyNamed(() => import("./pages/SalesReportPage"), "SalesReportPage");

/** Reports (Phase 10, D-168–D-172). */
export const reportsRoutes: RouteObject[] = [
  { path: "/reports", element: <ReportsHubPage /> },
  { path: "/reports/pnl", element: <ProfitLossPage /> },
  { path: "/reports/sales", element: <SalesReportPage /> },
];
