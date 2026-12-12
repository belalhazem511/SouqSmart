"use client";

import {
  Bell,
  ChevronDown,
  Menu,
  Search,
  ShoppingCart,
  UserRound,
} from "lucide-react";
import { useLocale, useTranslations } from "next-intl";
import { Link, usePathname, useRouter } from "@/i18n/navigation";
import { useCustomerExperience } from "@/features/customer-experience/state/CustomerExperienceProvider";
import type { AppLocale } from "@/i18n/routing";
import { BrandLogo } from "./BrandLogo";
import styles from "./storefront-shell.module.css";

type SiteHeaderProps = {
  isMenuOpen: boolean;
  onMenuClick: () => void;
};

export function SiteHeader({ isMenuOpen, onMenuClick }: SiteHeaderProps) {
  const t = useTranslations("Header");
  const locale = useLocale() as AppLocale;
  const pathname = usePathname();
  const router = useRouter();
  const { cartCount } = useCustomerExperience();
  const searchAction = `/${locale}/products`;

  function switchLocale(nextLocale: AppLocale) {
    router.replace(`${pathname}${window.location.search}${window.location.hash}`, {
      locale: nextLocale,
    });
  }

  return (
    <header className={styles.header}>
      <div className={styles.headerBrand}>
        <button
          type="button"
          className={styles.mobileMenuButton}
          onClick={onMenuClick}
          aria-label={t("openMenu")}
          aria-expanded={isMenuOpen}
          aria-controls="storefront-sidebar"
        >
          <Menu size={21} />
        </button>
        <BrandLogo />
      </div>

      <form className={styles.searchForm} action={searchAction} method="get" role="search">
        <label className={styles.visuallyHidden} htmlFor="storefront-search">
          {t("searchLabel")}
        </label>
        <input
          id="storefront-search"
          type="search"
          name="q"
          placeholder={t("searchPlaceholder")}
          autoComplete="off"
        />
        <button type="submit" aria-label={t("searchLabel")}>
          <Search size={19} />
        </button>
      </form>

      <div className={styles.headerActions}>
        <div className={styles.languageSwitcher} aria-label={t("language")}>
          <button
            type="button"
            className={locale === "en" ? styles.languageActive : ""}
            onClick={() => switchLocale("en")}
            aria-pressed={locale === "en"}
          >
            EN
          </button>
          <button
            type="button"
            className={locale === "ar" ? styles.languageActive : ""}
            onClick={() => switchLocale("ar")}
            aria-pressed={locale === "ar"}
          >
            AR
          </button>
        </div>

        <Link
          href="/account/notifications"
          className={styles.headerIconButton}
          aria-label={t("notifications")}
          title={t("notifications")}
        >
          <Bell size={20} />
          <span className={styles.notificationDot} />
        </Link>

        <Link href="/account" className={styles.accountButton} aria-label={t("account")}>
          <span className={styles.accountAvatar}>
            <UserRound size={20} />
          </span>
          <span className={styles.accountCopy}>
            <small>{t("greeting")}</small>
            <strong>{t("account")}</strong>
          </span>
          <ChevronDown size={16} />
        </Link>

        <Link href="/cart" className={styles.headerIconButton} aria-label={t("cart", { count: cartCount })} title={t("cart", { count: cartCount })}>
          <ShoppingCart size={21} />
          {cartCount > 0 && <span key={cartCount} className={styles.cartCountBadge}>{cartCount > 99 ? "99+" : cartCount}</span>}
        </Link>
      </div>
    </header>
  );
}
