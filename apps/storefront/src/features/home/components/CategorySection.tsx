import {
  Activity,
  Blinds,
  Camera,
  Lightbulb,
  PanelsTopLeft,
  Wifi,
} from "lucide-react";
import { useTranslations } from "next-intl";
import { Link } from "@/i18n/navigation";
import { categoryPreviews } from "../data/home.data";
import { SectionHeading } from "./SectionHeading";
import styles from "../home.module.css";

const categoryIcons = {
  switches: PanelsTopLeft,
  lighting: Lightbulb,
  curtains: Blinds,
  sensors: Activity,
  security: Camera,
  hubs: Wifi,
} as const;

export function CategorySection() {
  const t = useTranslations("Home.categories");

  return (
    <section id="categories" className={styles.section}>
      <SectionHeading title={t("title")} description={t("description")} />
      <div className={styles.categoryGrid}>
        {categoryPreviews.map((category) => {
          const Icon = categoryIcons[category.key];

          return (
            <Link
              className={styles.categoryCard}
              data-tone={category.tone}
              href={`/products?category=${category.key}`}
              key={category.key}
            >
              <span className={styles.categoryIcon}>
                <Icon size={31} strokeWidth={1.65} />
              </span>
              <strong>{t(category.key)}</strong>
            </Link>
          );
        })}
      </div>
    </section>
  );
}
