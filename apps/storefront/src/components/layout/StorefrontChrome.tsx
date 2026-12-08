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
  href?: string;
  enabled: boolean;
};

const navigationItems: NavigationItem[] = [
  { key: "home", icon: House, href: "/", enabled: true },
  { key: "products", icon: LayoutGrid, href: "/products", enabled: true },
  { key: "companies", icon: Building2, href: "/companies", enabled: true },
  { key: "brands", icon: Tag, href: "/brands", enabled: true },
  { key: "quotation", icon: FileText, href: "/quotations/new", enabled: true },
  { key: "orders", icon: Package, href: "/orders", enabled: true },
  { key: "quotations", icon: ClipboardList, href: "/account/quotations", enabled: true },
  { key: "wishlist", icon: Heart, href: "/account/wishlist", enabled: true },
  { key: "account", icon: UserRound, href: "/account", enabled: true },
  { key: "help", icon: CircleHelp, href: "/help", enabled: true },
];

type StorefrontChromeProps = {
  children: ReactNode;
  footer: ReactNode;
};

export function StorefrontChrome({ children, footer }: StorefrontChromeProps) {
  const [isSidebarOpen, setIsSidebarOpen] = useState(false);
  const pathname = usePathname();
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
    <div className={styles.shell}>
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

              if (!item.enabled || !item.href) {
                return (
                  <button
                    type="button"
                    className={styles.navLink}
                    key={item.key}
                    disabled
                    title={t("comingSoon")}
                  >
                    <Icon size={18} strokeWidth={1.9} />
                    <span>{t(item.key)}</span>
                    <small>{t("soon")}</small>
                  </button>
                );
              }

              const isActive =
                (item.key === "home" && pathname === "/") ||
                (item.key === "products" && pathname.startsWith("/products")) ||
                (item.key === "companies" && pathname.startsWith("/companies")) ||
                (item.key === "brands" && pathname.startsWith("/brands")) ||
                (item.key === "quotation" && pathname.startsWith("/quotations")) ||
                (item.key === "orders" && pathname.startsWith("/orders")) ||
                (item.key === "quotations" && pathname.startsWith("/account/quotations")) ||
                (item.key === "wishlist" && pathname.startsWith("/account/wishlist")) ||
                (item.key === "account" && pathname === "/account") ||
                (item.key === "help" && pathname.startsWith("/help"));

              return (
                <Link
                  href={item.href}
                  className={`${styles.navLink} ${isActive ? styles.navLinkActive : ""}`}
                  key={item.key}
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

        <main className={styles.mainContent}>{children}</main>
      </div>

      {footer}
    </div>
  );
}
