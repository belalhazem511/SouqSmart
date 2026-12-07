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
import { usePathname, useRouter } from "@/i18n/navigation";
import type { AppLocale } from "@/i18n/routing";
import { BrandLogo } from "./BrandLogo";
import styles from "./storefront-shell.module.css";

type SiteHeaderProps = {
  onMenuClick: () => void;
};

export function SiteHeader({ onMenuClick }: SiteHeaderProps) {
  const t = useTranslations("Header");
  const locale = useLocale() as AppLocale;
  const pathname = usePathname();
  const router = useRouter();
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

        <button
          type="button"
          className={styles.headerIconButton}
          aria-label={t("notifications")}
          title={t("comingSoon")}
          disabled
        >
          <Bell size={20} />
          <span className={styles.notificationDot} />
        </button>

        <button
          type="button"
          className={styles.accountButton}
          title={t("comingSoon")}
          disabled
        >
          <span className={styles.accountAvatar}>
            <UserRound size={20} />
          </span>
          <span className={styles.accountCopy}>
            <small>{t("greeting")}</small>
            <strong>{t("account")}</strong>
          </span>
          <ChevronDown size={16} />
        </button>

        <button
          type="button"
          className={styles.headerIconButton}
          aria-label={t("cart")}
          title={t("comingSoon")}
          disabled
        >
          <ShoppingCart size={21} />
        </button>
      </div>
    </header>
  );
}
