"use client";

import { useEffect, useState, type ReactNode } from "react";
import {
  ArrowUpRight,
  Building2,
  CircleHelp,
  ClipboardList,
  FileText,
  Heart,
  House,
  LayoutGrid,
  Package,
  Tag,
  UserRound,
  X,
} from "lucide-react";
import type { LucideIcon } from "lucide-react";
import { AnimatePresence, motion } from "motion/react";
import { useTranslations } from "next-intl";
import { Link, usePathname } from "@/i18n/navigation";
import { SiteHeader } from "./SiteHeader";
import styles from "./storefront-shell.module.css";

type NavigationItem = {
  key: string;
  icon: LucideIcon;
  href: string;
};

const navigationItems: NavigationItem[] = [
  { key: "home", icon: House, href: "/" },
  { key: "products", icon: LayoutGrid, href: "/products" },
  { key: "companies", icon: Building2, href: "/companies" },
  { key: "brands", icon: Tag, href: "/brands" },
  { key: "quotation", icon: FileText, href: "/quotations/new" },
  { key: "orders", icon: Package, href: "/orders" },
  { key: "quotations", icon: ClipboardList, href: "/account/quotations" },
  { key: "wishlist", icon: Heart, href: "/account/wishlist" },
  { key: "account", icon: UserRound, href: "/account" },
  { key: "help", icon: CircleHelp, href: "/help" },
];

// Prefer a specific child page (e.g. wishlist) over its parent (account).
function activeNavigationKey(path: string) {
  if (path.startsWith("/quotations/")) return "quotation";
  return navigationItems
    .filter(({ href }) => path === href || path.startsWith(href + "/"))
    .sort((a, b) => b.href.length - a.href.length)[0]?.key;
}

type StorefrontChromeProps = {
  children: ReactNode;
  footer: ReactNode;
};

export function StorefrontChrome({ children, footer }: StorefrontChromeProps) {
  const [isSidebarOpen, setIsSidebarOpen] = useState(false);
  const pathname = usePathname();
  const activeKey = activeNavigationKey(pathname);
  const t = useTranslations("Navigation");
  const headerT = useTranslations("Header");

  useEffect(() => {
    function closeSidebarOnEscape(event: KeyboardEvent) {
      if (event.key === "Escape") {
        setIsSidebarOpen(false);
      }
    }

    window.addEventListener("keydown", closeSidebarOnEscape);
    return () => window.removeEventListener("keydown", closeSidebarOnEscape);
  }, []);

  function closeSidebar() {
    setIsSidebarOpen(false);
  }

  return (
    <div className={styles.shell} data-home={pathname === "/"}>
      <SiteHeader isMenuOpen={isSidebarOpen} onMenuClick={() => setIsSidebarOpen(true)} />

      <div className={styles.workspace}>
        <aside
          id="storefront-sidebar"
          className={`${styles.sidebar} ${isSidebarOpen ? styles.sidebarOpen : ""}`}
          aria-label={t("sectionLabel")}
        >
          <div className={styles.sidebarHeading}>
            <span>{t("sectionLabel")}</span>
            <button
              type="button"
              className={styles.sidebarClose}
              onClick={closeSidebar}
              aria-label={headerT("closeMenu")}
            >
              <X size={18} />
            </button>
          </div>

          <nav className={styles.sidebarNav}>
            {navigationItems.map((item) => {
              const Icon = item.icon;

              const isActive = item.key === activeKey;

              return (
                <Link
                  href={item.href}
                  className={`${styles.navLink} ${isActive ? styles.navLinkActive : ""}`}
                  key={item.key}
                  data-section={item.key}
                  onClick={closeSidebar}
                  aria-current={isActive ? "page" : undefined}
                >
                  <Icon size={18} strokeWidth={1.9} />
                  <span>{t(item.key)}</span>
                  {item.key === "quotation" && <ArrowUpRight size={15} />}
                </Link>
              );
            })}
          </nav>

          <div className={styles.sidebarNote}>
            <span className={styles.sidebarNoteIcon}>
              <House size={18} />
            </span>
            <strong>{t("sidebarNoteTitle")}</strong>
            <p>{t("sidebarNoteDescription")}</p>
          </div>
        </aside>

        <AnimatePresence>
          {isSidebarOpen && (
            <motion.button
              key="sidebar-backdrop"
              type="button"
              className={styles.mobileBackdrop}
              aria-label={headerT("closeMenu")}
              onClick={closeSidebar}
              initial={{ opacity: 0 }}
              animate={{ opacity: 1 }}
              exit={{ opacity: 0 }}
              transition={{ duration: 0.18 }}
            />
          )}
        </AnimatePresence>

        <div className={styles.mainContent}>{children}</div>
      </div>

      {footer}
    </div>
  );
}
