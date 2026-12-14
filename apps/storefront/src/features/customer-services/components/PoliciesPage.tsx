"use client";

import {
  ArrowLeft,
  ArrowRight,
  FileText,
  LockKeyhole,
  PackageCheck,
  Truck,
  WalletCards,
} from "lucide-react";
import { useLocale, useTranslations } from "next-intl";
import { Link } from "@/i18n/navigation";
import { CustomerPageHeader } from "@/components/customer/CustomerPageHeader";
import styles from "../customer-services.module.css";

const policySections = [
  { id: "shipping", icon: Truck },
  { id: "returns", icon: PackageCheck },
  { id: "payments", icon: WalletCards },
  { id: "privacy", icon: LockKeyhole },
  { id: "terms", icon: FileText },
] as const;

export function PoliciesPage() {
  const t = useTranslations("Help.policies");
  const locale = useLocale();
  const BackIcon = locale === "ar" ? ArrowRight : ArrowLeft;

  return (
    <main className={styles.page}>
      <CustomerPageHeader
        eyebrow={t("eyebrow")}
        title={t("title")}
        description={t("description")}
      />

      <div className={styles.previewBanner}>
        <FileText size={18} />
        <span>{t("reviewNotice")}</span>
      </div>

      <div className={styles.policySectionList}>
        {policySections.map((section) => {
          const Icon = section.icon;

          return (
            <section className={styles.policySection} id={section.id} key={section.id}>
              <div className={styles.policySectionHeading}>
                <span>
                  <Icon size={20} />
                </span>
                <div>
                  <h2>{t(`sections.${section.id}.title`)}</h2>
                  <small className={styles.fieldHint}>{t("draftLabel")}</small>
                </div>
              </div>
              <p>{t(`sections.${section.id}.summary`)}</p>
              <ul>
                {[1, 2, 3].map((item) => (
                  <li key={item}>{t(`sections.${section.id}.points.${item}`)}</li>
                ))}
              </ul>
            </section>
          );
        })}
      </div>

      <Link href="/help" className={styles.textLink}>
        <BackIcon size={16} />
        {t("backToHelp")}
      </Link>
    </main>
  );
}
