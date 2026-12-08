import { CheckCircle2, Headphones } from "lucide-react";
import { useTranslations } from "next-intl";
import { Link } from "@/i18n/navigation";
import styles from "../home.module.css";

export function AssistanceCard() {
  const t = useTranslations("Home.assistance");
  const points = [t("pointOne"), t("pointTwo"), t("pointThree")];

  return (
    <aside id="quotation-assistance" className={styles.assistanceCard}>
      <span className={styles.assistanceIcon}>
        <Headphones size={27} strokeWidth={1.8} />
      </span>
      <span className={styles.assistanceEyebrow}>{t("eyebrow")}</span>
      <h2>{t("title")}</h2>
      <p className={styles.assistanceDescription}>{t("description")}</p>

      <ul className={styles.assistanceList}>
        {points.map((point) => (
          <li key={point}>
            <CheckCircle2 size={16} />
            <span>{point}</span>
          </li>
        ))}
      </ul>

      <Link href="/quotations/new" className={`${styles.assistanceButton} ${styles.assistanceLink}`}>
        {t("button")}
      </Link>
    </aside>
  );
}
