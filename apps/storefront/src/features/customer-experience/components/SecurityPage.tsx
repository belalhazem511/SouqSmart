import { KeyRound, LockKeyhole, ShieldCheck } from "lucide-react";
import { useTranslations } from "next-intl";
import { Link } from "@/i18n/navigation";
import { CustomerPageHeader } from "./CustomerPageHeader";
import { CustomerSectionNav } from "./CustomerSectionNav";
import styles from "../customer-experience.module.css";
import serviceStyles from "@/features/customer-services/customer-services.module.css";

export function SecurityPage() {
  const t = useTranslations("Account.security");

  return (
    <main className={styles.customerPage}>
      <CustomerPageHeader
        eyebrow={t("eyebrow")}
        title={t("title")}
        description={t("description")}
      />
      <CustomerSectionNav />

      <section className={styles.securitySettingsList}>
        <article className={styles.securitySetting}>
          <span className={styles.panelIcon}>
            <KeyRound size={20} />
          </span>
          <div>
            <strong>{t("passwordTitle")}</strong>
            <p>{t("passwordDescription")}</p>
          </div>
          <Link href="/auth/forgot-password" className={serviceStyles.textLink}>
            {t("passwordAction")}
          </Link>
        </article>

        <article className={styles.securitySetting}>
          <span className={styles.panelIcon}>
            <ShieldCheck size={20} />
          </span>
          <div>
            <strong>{t("twoFactorTitle")}</strong>
            <p>{t("twoFactorDescription")}</p>
          </div>
          <span className={styles.statusPill}>{t("notAvailable")}</span>
        </article>

        <article className={styles.securitySetting}>
          <span className={styles.panelIcon}>
            <LockKeyhole size={20} />
          </span>
          <div>
            <strong>{t("sessionsTitle")}</strong>
            <p>{t("sessionsDescription")}</p>
          </div>
          <span className={styles.statusPill}>{t("guestSession")}</span>
        </article>
      </section>

      <div className={serviceStyles.previewBanner}>
        <LockKeyhole size={18} />
        <span>{t("authGateDescription")}</span>
      </div>

      <div className={serviceStyles.buttonRow}>
        <Link href="/auth/login" className={serviceStyles.primaryButton}>
          {t("signInAction")}
        </Link>
        <Link href="/auth/register" className={serviceStyles.secondaryButton}>
          {t("registerAction")}
        </Link>
      </div>
    </main>
  );
}
