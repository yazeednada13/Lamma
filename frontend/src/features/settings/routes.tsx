import type { RouteObject } from "react-router";
import type { SettingsExtraSection } from "./components/SettingsSectionNav";
import { lazyNamed } from "@/shared/lib/lazyNamed";

// 12.B1: each page loads on first visit (its own chunk).
const AccountPage = lazyNamed(() => import("./pages/AccountPage"), "AccountPage");
const BusinessSettingsPage = lazyNamed(() => import("./pages/BusinessSettingsPage"), "BusinessSettingsPage");

/** Account and business settings screens (inside the authenticated app shell). */
export function createSettingsRoutes({ extraSections = [] }: { extraSections?: readonly SettingsExtraSection[] } = {}): RouteObject[] {
  return [
    { path: "/account", element: <AccountPage /> },
    { path: "/settings", element: <BusinessSettingsPage extraSections={extraSections} /> },
  ];
}
