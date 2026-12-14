import Image from "@/components/media/DemoImage";
import { brandPreviews } from "../data/home.data";
import { Link } from "@/i18n/navigation";
import { SectionHeading } from "./SectionHeading";
import { useTranslations } from "next-intl";
import styles from "../home.module.css";

export function BrandSection() {
  const t = useTranslations("Home.brands");

  return (
    <section id="brands" className={styles.section}>
      <SectionHeading
        title={t("title")}
        description={t("description")}
        action={{ href: "/brands", label: t("viewAll") }}
      />
      <div className={styles.brandGrid}>
        {brandPreviews.map((brand) => (
          <Link
            href={`/products?brand=${encodeURIComponent(brand.name)}`}
            className={styles.brandCard}
            key={brand.name}
          >
            <Image
              src={brand.image}
              alt={brand.name}
              width={160}
              height={40}
              className={styles.brandWordmark}
            />
          </Link>
        ))}
      </div>
    </section>
  );
}
