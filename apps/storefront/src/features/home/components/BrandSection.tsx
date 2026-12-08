import { brandPreviews } from "../data/home.data";
import { Link } from "@/i18n/navigation";
import { SectionHeading } from "./SectionHeading";
import { useTranslations } from "next-intl";
import styles from "../home.module.css";

export function BrandSection() {
  const t = useTranslations("Home.brands");

  return (
    <section id="brands" className={styles.section}>
      <SectionHeading title={t("title")} description={t("description")} />
      <div className={styles.brandGrid}>
        {brandPreviews.map((brand) => (
          <Link href="/brands" className={styles.brandCard} key={brand.name}>
            <span className={styles.brandWordmark} data-tone={brand.tone}>
              {brand.name}
            </span>
          </Link>
        ))}
      </div>
    </section>
  );
}
