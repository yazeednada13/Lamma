import type { RouteObject } from "react-router";
import { AdminLayout } from "./components/AdminLayout";
import { lazyNamed } from "@/shared/lib/lazyNamed";

// 12.B1: each page loads on first visit (its own chunk).
const AdminDashboardPage = lazyNamed(() => import("./pages/AdminDashboardPage"), "AdminDashboardPage");
const AdminPaymentsPage = lazyNamed(() => import("./pages/AdminPaymentsPage"), "AdminPaymentsPage");
const LeadsPage = lazyNamed(() => import("./pages/LeadsPage"), "LeadsPage");
const SubscriberPage = lazyNamed(() => import("./pages/SubscriberPage"), "SubscriberPage");
const SubscribersPage = lazyNamed(() => import("./pages/SubscribersPage"), "SubscribersPage");

/** The platform admin area (Phase 11-II); the app router places it under RequirePlatformAdmin. */
export const adminRoute: RouteObject = {
  path: "/admin",
  element: <AdminLayout />,
  children: [
    { index: true, element: <AdminDashboardPage /> },
    { path: "subscribers", element: <SubscribersPage /> },
    { path: "subscribers/:businessId", element: <SubscriberPage /> },
    { path: "payments", element: <AdminPaymentsPage /> },
    { path: "leads", element: <LeadsPage /> },
  ],
};
