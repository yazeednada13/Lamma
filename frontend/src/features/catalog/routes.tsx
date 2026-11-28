import type { RouteObject } from "react-router";
import type { CatalogSlots } from "./slots";
import { lazyNamed } from "@/shared/lib/lazyNamed";

// 12.B1: each page loads on first visit (its own chunk).
const CategoriesPage = lazyNamed(() => import("./pages/CategoriesPage"), "CategoriesPage");
const ProductDetailsPage = lazyNamed(() => import("./pages/ProductDetailsPage"), "ProductDetailsPage");
const ProductFormPage = lazyNamed(() => import("./pages/ProductFormPage"), "ProductFormPage");
const ProductsPage = lazyNamed(() => import("./pages/ProductsPage"), "ProductsPage");

/** Catalog screens (inside the authenticated app shell). Static paths win over ":id" in React Router. */
export function createCatalogRoutes(slots: CatalogSlots = {}): RouteObject[] {
  return [
    { path: "/products", element: <ProductsPage /> },
    { path: "/products/new", element: <ProductFormPage key="new" /> },
    { path: "/products/categories", element: <CategoriesPage /> },
    { path: "/products/:id", element: <ProductDetailsPage ordersSection={slots.productOrders} /> },
    { path: "/products/:id/edit", element: <ProductFormPage key="edit" /> },
  ];
}
