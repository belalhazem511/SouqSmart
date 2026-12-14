"use client";

import { DemoOrders } from "@souq-smart/ui";
import Link from "next/link";
import { useEffect, useState, type ReactNode } from "react";
import { Icon, type IconName } from "@souq-smart/ui";
import { getCompanyCopy, getCompanyNav } from "../data/company-portal.data";
import type { CompanyLocale, CompanySection } from "../types/company-portal.types";
import styles from "../company-portal.module.css";

type CompanyCopy = ReturnType<typeof getCompanyCopy>;

type CompanyPortalShellProps = {
  locale: CompanyLocale;
  activeSection: CompanySection;
  copy: CompanyCopy;
  searchQuery: string;
  onSearchChange: (value: string) => void;
  children: ReactNode;
};

export function CompanyPortalShell({
  locale,
  activeSection,
  copy,
  searchQuery,
  onSearchChange,
  children,
}: CompanyPortalShellProps) {
  const [mobileOpen, setMobileOpen] = useState(false);
  const [notificationsOpen, setNotificationsOpen] = useState(false);
  const [profileOpen, setProfileOpen] = useState(false);
  const nav = getCompanyNav(locale);
  const isRtl = locale === "ar";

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
    <div className={styles.portalShell} dir={isRtl ? "rtl" : "ltr"}>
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

        <div className={styles.companyIdentity}>
          <span className={styles.companyAvatar}>H</span>
          <span>
            <strong>{copy.companyName}</strong>
            <small>{copy.companyType}</small>
          </span>
        </div>

        <div className={styles.sidebarLabel}>{copy.workspace}</div>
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
                {item.key === "requests" && <span className={styles.navCount}>8</span>}
                {item.key === "orders" && <span className={styles.navCount}>12</span>}
              </Link>
            );
          })}
        </nav>

        <div className={styles.sidebarBottom}>
          <div className={styles.approvalCard}>
            <span className={styles.approvalIcon}>
              <Icon name="badge-check" size={17} />
            </span>
            <div>
              <strong>{isRtl ? "بائع معتمد" : "Approved seller"}</strong>
              <small>{isRtl ? "يمكنك إدارة عروض المنتجات" : "You can manage product offers"}</small>
            </div>
          </div>
          <div className={styles.sidebarFoot}>{copy.preview}</div>
        </div>
      </aside>

      <div className={styles.mainColumn}>
        <header className={styles.topbar}>
          <div className={styles.topbarStart}>
            <button
              className={`${styles.iconButton} ${styles.mobileMenuButton}`}
              type="button"
              aria-label={isRtl ? "فتح القائمة" : "Open navigation"}
              aria-expanded={mobileOpen}
              aria-controls="portal-sidebar"
              onClick={() => setMobileOpen(true)}
            >
              <Icon name="menu" size={20} />
            </button>
            <div className={styles.topbarContext}>
              <span className={styles.contextDot} />
              {copy.portal}
            </div>
          </div>

          <label className={styles.globalSearch}>
            <Icon name="search" size={17} />
            <input
              value={searchQuery}
              onChange={(event) => onSearchChange(event.target.value)}
              placeholder={copy.search}
              aria-label={copy.search}
            />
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
                <span className={styles.avatar}>HZ</span>
                <span className={styles.profileText}>
                  <strong>{copy.companyName}</strong>
                  <small>{isRtl ? "حساب الشركة" : "Company account"}</small>
                </span>
                <Icon name="chevron-down" size={15} />
              </button>
              {profileOpen && (
                <div className={`${styles.popoverPanel} ${styles.profilePopover}`}>
                  <strong>{copy.companyName}</strong>
                  <p>{copy.companyType}</p>
                  <span className={styles.previewChip}>{copy.common.preview}</span>
                </div>
              )}
            </div>
          </div>
        </header>

        <main className={styles.mainContent}>
          <div className={styles.contentMeta}>
            <span>{copy.portal}</span>
            <Icon name="chevron-right" size={13} />
            <strong>{copy.nav[activeSection]}</strong>
            <span className={styles.previewTag}>{copy.common.preview}</span>
          </div>
          <DemoOrders locale={locale} role="seller" section={activeSection} />
          {children}
          <footer className={styles.pageFooter}>
            <span>© 2026 SouqSmart</span>
            <span>{isRtl ? "مساحة معاينة للشركة" : "Company preview workspace"}</span>
          </footer>
        </main>
      </div>
    </div>
  );
}
