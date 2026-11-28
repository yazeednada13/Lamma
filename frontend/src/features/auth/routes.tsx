import type { RouteObject } from "react-router";
import { Navigate } from "react-router";
import { lazyNamed } from "@/shared/lib/lazyNamed";

// 12.B1: each page loads on first visit (its own chunk).
const ForgotPasswordPage = lazyNamed(() => import("./pages/ForgotPasswordPage"), "ForgotPasswordPage");
const LoginPage = lazyNamed(() => import("./pages/LoginPage"), "LoginPage");
const ResetPasswordPage = lazyNamed(() => import("./pages/ResetPasswordPage"), "ResetPasswordPage");
const RegisterPage = lazyNamed(() => import("./pages/RegisterPage"), "RegisterPage");

/** Public auth screens; the app router places them under RedirectIfAuthenticated. */
export const authRoutes: RouteObject[] = [
  { path: "/login", element: <LoginPage /> },
  { path: "/register", element: <RegisterPage /> },
  // The open sign-up is closed (D-160): new accounts start from the landing form.
  { path: "/signup", element: <Navigate to="/#join" replace /> },
  { path: "/forgot-password", element: <ForgotPasswordPage /> },
];

/** Reachable whether or not someone is signed in (it comes from an emailed link). */
export const resetPasswordRoute: RouteObject = { path: "/reset-password", element: <ResetPasswordPage /> };
