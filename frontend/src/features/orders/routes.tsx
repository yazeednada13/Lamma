import type { RouteObject } from "react-router";
import { lazyNamed } from "@/shared/lib/lazyNamed";

// 12.B1: each page loads on first visit (its own chunk).
const OrderDetailsPage = lazyNamed(() => import("./pages/OrderDetailsPage"), "OrderDetailsPage");
const OrderFormPage = lazyNamed(() => import("./pages/OrderFormPage"), "OrderFormPage");
const OrdersBoardPage = lazyNamed(() => import("./pages/OrdersBoardPage"), "OrdersBoardPage");
const OrdersPage = lazyNamed(() => import("./pages/OrdersPage"), "OrdersPage");
const PreOrdersPage = lazyNamed(() => import("./pages/PreOrdersPage"), "PreOrdersPage");

/** Order screens (Phases 5 and 8). Static paths win over ":id". */
export const ordersRoutes: RouteObject[] = [
  { path: "/orders", element: <OrdersPage /> },
  { path: "/orders/board", element: <OrdersBoardPage /> },
  { path: "/orders/preorders", element: <PreOrdersPage /> },
  { path: "/orders/new", element: <OrderFormPage key="new" /> },
  { path: "/orders/:id", element: <OrderDetailsPage /> },
  { path: "/orders/:id/edit", element: <OrderFormPage key="edit" /> },
];
