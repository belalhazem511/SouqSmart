import { useTranslations } from "next-intl";
import styles from "./customer-navigation.module.css";

type CustomerPageHeaderProps = {
  eyebrow: string;
  title: string;
  description: string;
};

export function CustomerPageHeader({
  eyebrow,
  title,
  description,
}: CustomerPageHeaderProps) {
  const t = useTranslations("Common");

  return (
    <header className={styles.pageHeader}>
      <div className={styles.pageHeaderCopy}>
        <span className={styles.pageEyebrow}>{eyebrow}</span>
        <h1>{title}</h1>
        <p>{description}</p>
      </div>
      <span className={styles.previewBadge}>{t("previewLabel")}</span>
    </header>
  );
}
