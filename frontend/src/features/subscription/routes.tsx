import type { RouteObject } from "react-router";
import { lazyNamed } from "@/shared/lib/lazyNamed";

// 12.B1: each page loads on first visit (its own chunk).
const ReadOnlyPage = lazyNamed(() => import("./pages/ReadOnlyPage"), "ReadOnlyPage");
const SubscriptionPage = lazyNamed(() => import("./pages/SubscriptionPage"), "SubscriptionPage");

/** The owner's subscription (Phase 11-II). */
export const subscriptionRoutes: RouteObject[] = [
  { path: "/subscription", element: <SubscriptionPage /> },
  { path: "/trial-expired", element: <ReadOnlyPage /> },
];
