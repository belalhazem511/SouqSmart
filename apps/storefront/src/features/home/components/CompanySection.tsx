import { companyDirectory } from "../../companies/data/companies.data";
import { Link } from "@/i18n/navigation";
import { SectionHeading } from "./SectionHeading";
import { useTranslations } from "next-intl";
import styles from "../home.module.css";

export function CompanySection() {
  const t = useTranslations("Home.companies");

  return (
    <section id="companies" className={styles.section}>
      <SectionHeading
        title={t("title")}
        description={t("description")}
        action={{ href: "/companies", label: t("viewAll") }}
      />
      <div className={styles.companyGrid}>
        {companyDirectory.map((company) => (
          <Link
            href={`/companies/${company.slug}`}
            className={styles.companyCard}
            key={company.name}
          >
            <span aria-hidden="true">{company.initial}</span>
            {company.name}
          </Link>
        ))}
      </div>
    </section>
  );
}
