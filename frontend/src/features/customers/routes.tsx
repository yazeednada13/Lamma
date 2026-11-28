import type { RouteObject } from "react-router";
import type { CustomersSlots } from "./slots";
import { lazyNamed } from "@/shared/lib/lazyNamed";

// 12.B1: each page loads on first visit (its own chunk).
const CustomerProfilePage = lazyNamed(() => import("./pages/CustomerProfilePage"), "CustomerProfilePage");
const CustomersPage = lazyNamed(() => import("./pages/CustomersPage"), "CustomersPage");

/** Customer screens. `/customers/new` is the list with the quick-add drawer open (topbar and hub "عميل" entries). */
export function createCustomersRoutes(slots: CustomersSlots = {}): RouteObject[] {
  return [
    { path: "/customers", element: <CustomersPage /> },
    { path: "/customers/new", element: <CustomersPage /> },
    { path: "/customers/:id", element: <CustomerProfilePage ordersSection={slots.customerOrders} /> },
  ];
}
