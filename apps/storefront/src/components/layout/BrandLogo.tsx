"use client";

import { House } from "lucide-react";
import { useTranslations } from "next-intl";
import { Link } from "@/i18n/navigation";
import styles from "./storefront-shell.module.css";

type BrandLogoProps = {
  compact?: boolean;
};

export function BrandLogo({ compact = false }: BrandLogoProps) {
  const t = useTranslations("Brand");

  return (
    <Link href="/" className={styles.brandLogo} aria-label={t("homeLabel")}>
      <span className={styles.brandSymbol} aria-hidden="true">
        <House size={compact ? 25 : 31} strokeWidth={2.7} />
      </span>
      <span className={styles.brandText}>
        <strong>
          Souq<span>Smart</span>
        </strong>
        {!compact && <small>{t("tagline")}</small>}
      </span>
    </Link>
  );
}
