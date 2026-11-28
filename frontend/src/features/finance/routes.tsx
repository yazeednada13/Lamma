import type { RouteObject } from "react-router";
import { lazyNamed } from "@/shared/lib/lazyNamed";

// 12.B1: each page loads on first visit (its own chunk).
const CourierPage = lazyNamed(() => import("./pages/CourierPage"), "CourierPage");
const ExpensesPage = lazyNamed(() => import("./pages/ExpensesPage"), "ExpensesPage");
const FinanceOverviewPage = lazyNamed(() => import("./pages/FinanceOverviewPage"), "FinanceOverviewPage");

/** Finance screens (Phase 7). `/finance/payments` belongs to the payments feature (Phase 6). */
export const financeRoutes: RouteObject[] = [
  { path: "/finance", element: <FinanceOverviewPage /> },
  { path: "/finance/expenses", element: <ExpensesPage /> },
  { path: "/finance/courier", element: <CourierPage /> },
];
