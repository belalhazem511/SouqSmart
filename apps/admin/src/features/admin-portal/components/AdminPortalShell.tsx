"use client";

import { DepartmentManager } from "./DepartmentManager";
import { DemoOrders } from "@souq-smart/ui";
import Link from "next/link";
import Image from "next/image";
import { useEffect, useState, type ReactNode } from "react";
import { Icon, type IconName } from "@souq-smart/ui";
import { getAdminNav, getAdminCopy } from "../data/admin-portal.data";
import type { AdminLocale, AdminSection } from "../types/admin-portal.types";
import styles from "../admin-portal.module.css";
import referenceShell from "../admin-reference-shell.module.css";
import { isReferenceSection } from "./AdminReferenceWorkspace";

type AdminCopy = ReturnType<typeof getAdminCopy>;

type AdminPortalShellProps = {
  locale: AdminLocale;
  activeSection: AdminSection;
  copy: AdminCopy;
  searchQuery: string;
  onSearchChange: (value: string) => void;
  children: ReactNode;
};

export function AdminPortalShell({
  locale,
  activeSection,
  copy,
  searchQuery,
  onSearchChange,
  children,
}: AdminPortalShellProps) {
  const [mobileOpen, setMobileOpen] = useState(false);
  const [notificationsOpen, setNotificationsOpen] = useState(false);
  const [profileOpen, setProfileOpen] = useState(false);
  const [manage, setManage] = useState(false);
  const nav = getAdminNav(locale);
  const isRtl = locale === "ar";
  const referenceLayout = isReferenceSection(activeSection);

  useEffect(() => {
    function closeTransientUi(event: KeyboardEvent) {
      if (event.key === "Escape") {
        setMobileOpen(false);
        setNotificationsOpen(false);
        setProfileOpen(false);
      }
    }

    window.addEventListener("keydown", closeTransientUi);
    return () => window.removeEventListener("keydown", closeTransientUi);
  }, []);
  const sectionPath = activeSection === "overview" ? "" : `/${activeSection}`;
  const enHref = `/en${sectionPath}`;
  const arHref = `/ar${sectionPath}`;

  return (
    <div
      className={`${styles.portalShell} ${referenceLayout ? referenceShell.shell : ""}`}
      data-admin-section={activeSection}
      dir={isRtl ? "rtl" : "ltr"}
    >
      {mobileOpen && (
        <button
          className={styles.mobileScrim}
          type="button"
          aria-label={copy.common.close}
          onClick={() => setMobileOpen(false)}
        />
      )}
      <aside
        id="portal-sidebar"
        aria-label={copy.portal}
        className={`${styles.sidebar} ${mobileOpen ? styles.sidebarOpen : ""}`}
      >
        <Link
          href={`/${locale}`}
          className={styles.brandLockup}
          onClick={() => setMobileOpen(false)}
        >
          <span className={styles.brandMark}>
            <Icon name="home" size={23} strokeWidth={2.2} />
          </span>
          <span className={styles.brandWords}>
            <strong>
              Souq<span>Smart</span>
            </strong>
            <small>{copy.brandTagline}</small>
          </span>
        </Link>

        <div className={styles.sidebarLabel}>
          {referenceLayout ? (isRtl ? "الإدارة" : "Admin") : copy.workspace}
        </div>
        <nav className={styles.sideNav} aria-label={copy.portal}>
          {nav.map((item) => {
            const href = item.key === "overview" ? `/${locale}` : `/${locale}/${item.key}`;
            const isActive = item.key === activeSection;
            return (
              <Link
                key={item.key}
                href={href}
                onClick={() => setMobileOpen(false)}
                className={`${styles.navLink} ${isActive ? styles.navLinkActive : ""}`}
                aria-current={isActive ? "page" : undefined}
              >
                <Icon name={item.icon as IconName} size={18} />
                <span>{item.label}</span>
                {!referenceLayout && item.key === "companies" && (
                  <span className={styles.navCount}>4</span>
                )}
                {!referenceLayout && item.key === "products" && (
                  <span className={styles.navCount}>12</span>
                )}
              </Link>
            );
          })}
          <button
            type="button"
            className={styles.navLink}
            style={{ width: "100%", cursor: "pointer", textAlign: "start" }}
            onClick={() => {
              setMobileOpen(false);
              setManage(true);
            }}
          >
            <Icon name="layers" size={18} />
            <span>{isRtl ? "الأقسام" : "Departments"}</span>
          </button>
        </nav>

        {!referenceLayout && (
          <div className={styles.sidebarBottom}>
            <div className={styles.securityCard}>
              <span className={styles.securityIcon}>
                <Icon name="shield-check" size={17} />
              </span>
              <div>
                <strong>{isRtl ? "الحساب محمي" : "Account protected"}</strong>
                <small>
                  {isRtl ? "المصادقة الثنائية مطلوبة" : "Two-factor authentication required"}
                </small>
              </div>
            </div>
            <div className={styles.sidebarFoot}>{copy.preview}</div>
          </div>
        )}
      </aside>

      <div className={styles.mainColumn}>
        <header className={styles.topbar}>
          <div className={styles.topbarStart}>
            <button
              className={styles.iconButton + " " + styles.mobileMenuButton}
              type="button"
              aria-label={isRtl ? "فتح القائمة" : "Open navigation"}
              aria-expanded={mobileOpen}
              aria-controls="portal-sidebar"
              onClick={() => setMobileOpen(true)}
            >
              <Icon name="menu" size={20} />
            </button>
            <Link href={`/${locale}`} className={styles.desktopBrand} aria-label={copy.brand}>
              <Image
                src="/images/souqsmart-logo.webp"
                alt={copy.brand}
                width={192}
                height={39}
                unoptimized
              />
            </Link>
            <div className={styles.topbarContext}>
              <span className={styles.contextDot} />
              {copy.portal}
            </div>
          </div>

          <label className={styles.globalSearch}>
            {!referenceLayout && <Icon name="search" size={17} />}
            <input
              value={searchQuery}
              onChange={(event) => onSearchChange(event.target.value)}
              placeholder={copy.search}
              aria-label={copy.search}
            />
            {referenceLayout && (
              <span className={referenceShell.searchIcon}>
                <Icon name="search" size={17} />
              </span>
            )}
          </label>

          <div className={styles.topbarActions}>
            <div className={styles.languageSwitch} aria-label={copy.language}>
              <Link href={enHref} className={!isRtl ? styles.languageActive : ""}>
                EN
              </Link>
              <Link href={arHref} className={isRtl ? styles.languageActive : ""}>
                AR
              </Link>
            </div>
            <div className={styles.popoverAnchor}>
              <button
                className={styles.iconButton}
                type="button"
                aria-label={copy.notifications}
                aria-expanded={notificationsOpen}
                onClick={() => {
                  setNotificationsOpen((open) => !open);
                  setProfileOpen(false);
                }}
              >
                <Icon name="bell" size={19} />
                <span className={styles.notificationDot} />
              </button>
              {notificationsOpen && (
                <div className={styles.popoverPanel}>
                  <strong>{copy.notifications}</strong>
                  <p>{copy.notificationsEmpty}</p>
                </div>
              )}
            </div>
            <div className={styles.popoverAnchor}>
              <button
                className={styles.profileButton}
                type="button"
                aria-expanded={profileOpen}
                onClick={() => {
                  setProfileOpen((open) => !open);
                  setNotificationsOpen(false);
                }}
              >
                <span className={styles.avatar}>
                  {referenceLayout ? <Icon name="user-round" size={21} /> : "AH"}
                </span>
                <span className={styles.profileText}>
                  <strong>{copy.adminName}</strong>
                  <small>{copy.adminRole}</small>
                </span>
                <Icon name="chevron-down" size={15} />
              </button>
              {profileOpen && (
                <div className={styles.popoverPanel + " " + styles.profilePopover}>
                  <strong>{copy.adminName}</strong>
                  <p>{copy.adminRole}</p>
                  <span className={styles.previewChip}>{copy.common.preview}</span>
                </div>
              )}
            </div>
          </div>
        </header>

        <main className={styles.mainContent}>
          {!referenceLayout && (
            <div className={styles.contentMeta}>
              <span>{copy.portal}</span>
              <Icon name="chevron-right" size={13} />
              <strong>{copy.nav[activeSection]}</strong>
              <span className={styles.previewTag}>{copy.common.preview}</span>
            </div>
          )}
          {manage && <DepartmentManager ar={isRtl} close={() => setManage(false)} />}
          <DemoOrders locale={locale} role="admin" section={activeSection} />
          {children}
          <footer className={styles.pageFooter}>
            <span>© 2026 SouqSmart</span>
            <span>{isRtl ? "بيئة معاينة داخلية" : "Internal preview environment"}</span>
          </footer>
        </main>
      </div>
    </div>
  );
}
