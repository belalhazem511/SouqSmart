import { productCatalog } from "../../products/data/products.data";
import type { StoreDepartment } from "@souq-smart/ui";
import { departmentUrl } from "../../products/data/departments";
import { Search } from "lucide-react";
import { useLocale, useTranslations } from "next-intl";
import { productPreviews } from "../data/home.data";
import { ProductCard } from "./ProductCard";
import { SectionHeading } from "./SectionHeading";
import styles from "../home.module.css";

type FeaturedProductsSectionProps = {
  department?: StoreDepartment;
  searchTerm: string;
};

export function FeaturedProductsSection({ searchTerm, department }: FeaturedProductsSectionProps) {
  const t = useTranslations("Home.products");
  const itemT = useTranslations("Catalog.items");
  const locale = useLocale();
  const normalizedQuery = searchTerm.trim().toLocaleLowerCase(locale);

  const market = useTranslations("Market");
  const items = !department
    ? productPreviews
    : productCatalog.filter((item) => department.categories.includes(item.category)).slice(0, 4);
  const filteredProducts = items.filter((product) => {
    const searchableText = [
      itemT(`${product.messageKey}.title`),
      itemT(`${product.messageKey}.description`),
      product.brand,
    ]
      .join(" ")
      .toLocaleLowerCase(locale);

    return searchableText.includes(normalizedQuery);
  });

  return (
    <section id="featured-products" className={styles.productsSection}>
      <SectionHeading
        title={!department ? t("title") : locale === "ar" ? department.ar : department.en}
        description={market("featured")}
        action={{
          href: !department ? "/products" : departmentUrl(department),
          label: t("viewAll"),
        }}
      />

      <div className={styles.productsMeta}>
        <span>{t("previewLabel")}</span>
        {searchTerm.trim() && (
          <span className={styles.searchNotice}>
            <Search size={13} />
            {searchTerm}
          </span>
        )}
      </div>

      {filteredProducts.length > 0 ? (
        <div className={styles.productGrid}>
          {filteredProducts.map((product) => (
            <ProductCard key={product.messageKey} product={product} />
          ))}
        </div>
      ) : (
        <div className={styles.emptyState}>
          <span className={styles.emptyIcon}>
            <Search size={23} />
          </span>
          <strong>{t("emptyTitle")}</strong>
          <p>{t("emptyDescription")}</p>
        </div>
      )}
    </section>
  );
}
