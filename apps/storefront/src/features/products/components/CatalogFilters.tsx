import { useLocale, useTranslations } from "next-intl";
import { Link } from "@/i18n/navigation";
import type { CatalogSort, ProductCategory } from "../data/products.data";
import styles from "../products.module.css";

type CatalogFiltersProps = {
  brands: string[];
  categories: ProductCategory[];
  query: string;
  categoryFilters: ProductCategory[];
  brandFilters: string[];
  minPrice?: number;
  maxPrice?: number;
  inStockOnly: boolean;
  sort: CatalogSort;
};

export function CatalogFilters({
  brands,
  categories,
  query,
  categoryFilters,
  brandFilters,
  minPrice,
  maxPrice,
  inStockOnly,
  sort,
}: CatalogFiltersProps) {
  const t = useTranslations("Catalog");
  const categoryT = useTranslations("Catalog.categories");
  const locale = useLocale();

  return (
    <details className={styles.filterPanel} open>
      <summary className={styles.filterSummary}>
        <span>{t("filters.title")}</span>
        <span className={styles.filterSummaryHint}>{t("filters.edit")}</span>
      </summary>

      <form className={styles.filterForm} action={`/${locale}/products`} method="get">
        <input type="hidden" name="sort" value={sort} />
        <div className={styles.filterGroup}>
          <label className={styles.filterLabel} htmlFor="catalog-filter-search">
            {t("filters.search")}
          </label>
          <input
            id="catalog-filter-search"
            className={styles.filterInput}
            type="search"
            name="q"
            defaultValue={query}
            placeholder={t("filters.searchPlaceholder")}
          />
        </div>

        <fieldset className={styles.filterGroup}>
          <legend className={styles.filterLabel}>{t("filters.category")}</legend>
          <div className={styles.filterOptions}>
            {categories.map((category) => (
              <label className={styles.filterOption} key={category}>
                <input
                  type="checkbox"
                  name="category"
                  value={category}
                  defaultChecked={categoryFilters.includes(category)}
                />
                <span>{categoryT(category)}</span>
              </label>
            ))}
          </div>
        </fieldset>

        <fieldset className={styles.filterGroup}>
          <legend className={styles.filterLabel}>{t("filters.brand")}</legend>
          <div className={styles.filterOptions}>
            {brands.map((brand) => (
              <label className={styles.filterOption} key={brand}>
                <input
                  type="checkbox"
                  name="brand"
                  value={brand}
                  defaultChecked={brandFilters.includes(brand)}
                />
                <span>{brand}</span>
              </label>
            ))}
          </div>
        </fieldset>

        <fieldset className={styles.filterGroup}>
          <legend className={styles.filterLabel}>{t("filters.priceRange")}</legend>
          <div className={styles.priceInputs}>
            <label>
              <span>{t("filters.minimum")}</span>
              <input
                className={styles.filterInput}
                type="number"
                name="minPrice"
                min="0"
                inputMode="numeric"
                defaultValue={minPrice ?? ""}
              />
            </label>
            <label>
              <span>{t("filters.maximum")}</span>
              <input
                className={styles.filterInput}
                type="number"
                name="maxPrice"
                min="0"
                inputMode="numeric"
                defaultValue={maxPrice ?? ""}
              />
            </label>
          </div>
        </fieldset>

        <label className={`${styles.filterOption} ${styles.stockFilter}`}>
          <input type="checkbox" name="inStock" value="1" defaultChecked={inStockOnly} />
          <span>{t("filters.inStockOnly")}</span>
        </label>

        <div className={styles.filterActions}>
          <button className={styles.applyFiltersButton} type="submit">
            {t("filters.apply")}
          </button>
          <Link className={styles.clearFiltersLink} href="/products">
            {t("filters.clear")}
          </Link>
        </div>
      </form>
    </details>
  );
}
