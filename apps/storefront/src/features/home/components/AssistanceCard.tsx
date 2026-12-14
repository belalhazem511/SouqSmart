import { ArrowRight, Headset, CheckCircle2 } from "lucide-react";
import { useTranslations } from "next-intl";
import { Link } from "@/i18n/navigation";
import styles from "../home.module.css";

export function AssistanceCard() {
  const t = useTranslations("Home.assistance");
  return (
    <aside id="quotation-assistance" className={styles.assistanceCard}>
      <Headset size={35} color="#1266dc" aria-hidden="true" />
      <h2>{t("title")}</h2>
      <p className={styles.assistanceDescription}>{t("description")}</p>

      <ul>
        {["pointOne", "pointTwo", "pointThree"].map((key) => (
          <li key={key}>
            <CheckCircle2 size={15} aria-hidden="true" />
            {t(key)}
          </li>
        ))}
      </ul>
      <Link href="/quotations/assisted" className={styles.assistanceButton}>
        {t("button")}
        <ArrowRight size={14} aria-hidden="true" className={styles.heroArrow} />
      </Link>
    </aside>
  );
}
