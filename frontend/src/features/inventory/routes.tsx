import type { RouteObject } from "react-router";
import { lazyNamed } from "@/shared/lib/lazyNamed";

// 12.B1: each page loads on first visit (its own chunk).
const ExpiryPage = lazyNamed(() => import("./pages/ExpiryPage"), "ExpiryPage");
const InventoryPage = lazyNamed(() => import("./pages/InventoryPage"), "InventoryPage");
const MovementsPage = lazyNamed(() => import("./pages/MovementsPage"), "MovementsPage");
const ReceivePage = lazyNamed(() => import("./pages/ReceivePage"), "ReceivePage");

/** Inventory screens (inside the authenticated app shell). */
export const inventoryRoutes: RouteObject[] = [
  { path: "/inventory", element: <InventoryPage /> },
  { path: "/inventory/receive", element: <ReceivePage /> },
  { path: "/inventory/movements", element: <MovementsPage /> },
  { path: "/inventory/expiry", element: <ExpiryPage /> },
];
