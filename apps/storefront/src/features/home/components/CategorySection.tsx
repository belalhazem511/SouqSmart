import Image from "@/components/media/DemoImage";
import { useTranslations } from "next-intl";
import { Link } from "@/i18n/navigation";
import { categoryPreviews } from "../data/home.data";
import { SectionHeading } from "./SectionHeading";
import styles from "../home.module.css";

export function CategorySection() {
  const t = useTranslations("Home.categories");

  return (
    <section id="categories" className={styles.section}>
      <SectionHeading title={t("title")} description={t("description")} />
      <div className={styles.categoryGrid}>
        {categoryPreviews.map((category) => {
          return (
            <Link
              className={styles.categoryCard}
              data-tone={category.tone}
              href={`/products?category=${category.key}`}
              key={category.key}
            >
              <span className={styles.categoryIcon}>
                <Image src={category.image} alt="" width={192} height={192} className={styles.categoryImage} />
              </span>
              <strong>{t(category.key)}</strong>
            </Link>
          );
        })}
      </div>
    </section>
  );
}
