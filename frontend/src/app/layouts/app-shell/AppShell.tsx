import { Suspense, type ReactNode } from "react";
import { Outlet, useLocation } from "react-router";
import { sectionOf } from "@/app/navigation/navigation";
import { PageSkeleton } from "@/shared/ui/feedback/Skeleton";
import { BottomBar } from "./BottomBar";
import { OfflineBanner } from "./OfflineBanner";
import { PeekSticker } from "./PeekSticker";
import { Sidebar, type NavBadge } from "./Sidebar";
import { Topbar } from "./Topbar";
import { useSidebarCollapse } from "./useSidebarCollapse";

export interface AppShellSlots {
  /** Under the sidebar brand row. */
  sidebarHeader?: ReactNode;
  /** Bottom of the sidebar. */
  sidebarFooter?: ReactNode;
  /** End of the top bar (e.g. the account menu). */
  topbarEnd?: ReactNode;
  /** Banners above the top bar (after the offline banner). */
  banners?: ReactNode;
  /** Sidebar counters per nav key (D-158). Plain data: the shell never knows where they come from. */
  navBadges?: Readonly<Record<string, NavBadge>>;
}

/**
 * The authenticated app frame (prototype shell): sidebar, top bar, page outlet and mobile bottom bar.
 * Layout composition only — it holds no session, auth or business logic; features fill the slots.
 */
export function AppShell({ sidebarHeader, sidebarFooter, topbarEnd, banners, navBadges }: AppShellSlots) {
  const { pathname } = useLocation();
  const section = sectionOf(pathname);
  const { collapsed, toggle } = useSidebarCollapse();

  return (
    <div className={`app${collapsed ? " is-collapsed" : ""}`} id="app">
      {/* 12.B2: the first Tab stop jumps past the sidebar. */}
      <a className="skip-link" href="#page">
        تخطّى للمحتوى
      </a>
      <Sidebar
        section={section}
        pathname={pathname}
        collapsed={collapsed}
        onToggleCollapse={toggle}
        header={sidebarHeader}
        footer={sidebarFooter}
        badges={navBadges}
      />
      <div className="main">
        <OfflineBanner />
        {banners}
        <Topbar end={topbarEnd} />
        <main className="page" id="page" tabIndex={-1}>
          {/* 12.B1: pages load on demand; the shell stays while one arrives. */}
          <Suspense fallback={<PageSkeleton />}>
            <Outlet />
          </Suspense>
        </main>
      </div>
      <BottomBar section={section} />
      <PeekSticker section={section} pathname={pathname} />
    </div>
  );
}
