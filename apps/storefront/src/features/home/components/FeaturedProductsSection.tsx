import { Search } from "lucide-react";
import { useLocale, useTranslations } from "next-intl";
import { productPreviews } from "../data/home.data";
import { ProductCard } from "./ProductCard";
import { SectionHeading } from "./SectionHeading";
import styles from "../home.module.css";

type FeaturedProductsSectionProps = {
  searchTerm: string;
};

export function FeaturedProductsSection({
  searchTerm,
}: FeaturedProductsSectionProps) {
  const t = useTranslations("Home.products");
  const itemT = useTranslations("Home.products.items");
  const locale = useLocale();
  const normalizedQuery = searchTerm.trim().toLocaleLowerCase(locale);

  const filteredProducts = productPreviews.filter((product) => {
    const searchableText = [
      itemT(`${product.id}.title`),
      itemT(`${product.id}.description`),
      product.brand,
    ]
      .join(" ")
      .toLocaleLowerCase(locale);

    return searchableText.includes(normalizedQuery);
  });

  const formatter = new Intl.NumberFormat(locale === "ar" ? "ar-EG" : "en-EG", {
    style: "currency",
    currency: "EGP",
    maximumFractionDigits: 0,
  });

  return (
    <section id="featured-products" className={styles.productsSection}>
      <SectionHeading title={t("title")} description={t("description")} />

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
            <ProductCard
              key={product.id}
              product={{
                ...product,
                title: itemT(`${product.id}.title`),
                description: itemT(`${product.id}.description`),
                priceLabel: formatter.format(product.price),
              }}
            />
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
