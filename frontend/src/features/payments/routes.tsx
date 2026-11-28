import type { RouteObject } from "react-router";
import { lazyNamed } from "@/shared/lib/lazyNamed";

// 12.B1: each page loads on first visit (its own chunk).
const PaymentsPage = lazyNamed(() => import("./pages/PaymentsPage"), "PaymentsPage");

/** Payments & receivables screens (Phase 6). `/finance` (overview) stays a planned route until Phase 7. */
export const paymentsRoutes: RouteObject[] = [{ path: "/finance/payments", element: <PaymentsPage /> }];
