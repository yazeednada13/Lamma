import type { RouteObject } from "react-router";
import { lazyNamed } from "@/shared/lib/lazyNamed";

// 12.B1: each page loads on first visit (its own chunk).
const OnboardingPage = lazyNamed(() => import("./pages/OnboardingPage"), "OnboardingPage");

/** Signed-in owners without a business; the app router places it under RequireAuth + RequireNotOnboarded. */
export const onboardingRoute: RouteObject = { path: "/onboarding", element: <OnboardingPage /> };
