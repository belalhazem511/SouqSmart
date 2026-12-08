import Image from "@/components/media/DemoImage";
import { companyPreviews } from "../data/home.data";
import { Link } from "@/i18n/navigation";
import { SectionHeading } from "./SectionHeading";
import { useTranslations } from "next-intl";
import styles from "../home.module.css";

export function CompanySection() {
  const t = useTranslations("Home.companies");

  return (
    <section id="companies" className={styles.section}>
      <SectionHeading title={t("title")} description={t("description")} action={{ href: "/companies", label: t("viewAll") }} />
      <div className={styles.companyGrid}>
        {companyPreviews.map((company) => (
          <Link href={`/companies/${company.slug}`} className={styles.companyCard} key={company.name}>
            <Image src={company.image} alt={company.name} width={160} height={40} className={styles.companyWordmark} />
          </Link>
        ))}
      </div>
    </section>
  );
}
