import { companyPreviews } from "../data/home.data";
import { SectionHeading } from "./SectionHeading";
import { useTranslations } from "next-intl";
import styles from "../home.module.css";

export function CompanySection() {
  const t = useTranslations("Home.companies");

  return (
    <section id="companies" className={styles.section}>
      <SectionHeading title={t("title")} description={t("description")} />
      <div className={styles.companyGrid}>
        {companyPreviews.map((company) => (
          <div className={styles.companyCard} key={company.name}>
            <span
              className={styles.companyMark}
              data-tone={company.tone}
              aria-hidden="true"
            >
              {company.initial}
            </span>
            <strong>{company.name}</strong>
          </div>
        ))}
      </div>
    </section>
  );
}
