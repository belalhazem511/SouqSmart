import { KeyRound, LockKeyhole, ShieldCheck } from "lucide-react";
import { useTranslations } from "next-intl";
import { CustomerPageHeader } from "./CustomerPageHeader";
import { CustomerSectionNav } from "./CustomerSectionNav";
import styles from "../customer-experience.module.css";

export function SecurityPage() {
  const t = useTranslations("Account.security");

  return (
    <main className={styles.customerPage}>
      <CustomerPageHeader eyebrow={t("eyebrow")} title={t("title")} description={t("description")} />
      <CustomerSectionNav />
      <section className={styles.securitySettingsList}>
        <article className={styles.securitySetting}><span className={styles.panelIcon}><KeyRound size={20} /></span><div><strong>{t("passwordTitle")}</strong><p>{t("passwordDescription")}</p></div><span className={styles.statusPill}>{t("notAvailable")}</span></article>
        <article className={styles.securitySetting}><span className={styles.panelIcon}><ShieldCheck size={20} /></span><div><strong>{t("twoFactorTitle")}</strong><p>{t("twoFactorDescription")}</p></div><span className={styles.statusPill}>{t("notAvailable")}</span></article>
        <article className={styles.securitySetting}><span className={styles.panelIcon}><LockKeyhole size={20} /></span><div><strong>{t("sessionsTitle")}</strong><p>{t("sessionsDescription")}</p></div><span className={styles.statusPill}>{t("guestSession")}</span></article>
      </section>
      <div className={styles.registrationGate}><LockKeyhole size={19} /><div><strong>{t("authGateTitle")}</strong><p>{t("authGateDescription")}</p></div></div>
    </main>
  );
}
