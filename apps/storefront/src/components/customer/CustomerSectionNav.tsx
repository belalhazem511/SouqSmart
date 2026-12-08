"use client";

import {
  Bell,
  FileText,
  Heart,
  LayoutDashboard,
  MapPin,
  RotateCcw,
  Settings,
  ShieldCheck,
} from "lucide-react";
import { useTranslations } from "next-intl";
import { Link, usePathname } from "@/i18n/navigation";
import styles from "./customer-navigation.module.css";

const accountLinks = [
  { key: "overview", href: "/account", icon: LayoutDashboard },
  { key: "wishlist", href: "/account/wishlist", icon: Heart },
  { key: "addresses", href: "/account/addresses", icon: MapPin },
  { key: "notifications", href: "/account/notifications", icon: Bell },
  { key: "security", href: "/account/security", icon: ShieldCheck },
  { key: "returns", href: "/account/returns", icon: RotateCcw },
  { key: "settings", href: "/account/settings", icon: Settings },
  { key: "quotations", href: "/account/quotations", icon: FileText },
] as const;

export function CustomerSectionNav() {
  const t = useTranslations("Account.nav");
  const pathname = usePathname();

  return (
    <nav className={styles.accountNav} aria-label={t("label")}>
      {accountLinks.map((item) => {
        const Icon = item.icon;
        const active =
          pathname === item.href ||
          (item.href !== "/account" && pathname.startsWith(`${item.href}/`));

        return (
          <Link
            href={item.href}
            key={item.key}
            className={`${styles.accountNavLink} ${active ? styles.accountNavLinkActive : ""}`}
            aria-current={active ? "page" : undefined}
          >
            <Icon size={17} />
            <span>{t(item.key)}</span>
          </Link>
        );
      })}
    </nav>
  );
}
