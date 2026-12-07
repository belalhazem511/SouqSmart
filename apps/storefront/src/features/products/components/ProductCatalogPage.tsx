import { Search, ShieldCheck, Shapes } from "lucide-react";
import { useLocale, useTranslations } from "next-intl";
import { Link } from "@/i18n/navigation";
import { CatalogFilters } from "./CatalogFilters";
import { CatalogProductGrid } from "./CatalogProductGrid";
import type {
  CatalogProduct,
  CatalogSort,
  ProductCategory,
} from "../data/products.data";
import styles from "../products.module.css";

type ProductCatalogPageProps = {
  products: CatalogProduct[];
  brands: string[];
  query: string;
  categoryFilters: ProductCategory[];
  brandFilters: string[];
  minPrice?: number;
  maxPrice?: number;
  inStockOnly: boolean;
  sort: CatalogSort;
  categories: ProductCategory[];
  totalProducts: number;
  trustedSellerCount: number;
  categoryCount: number;
  resultLabel: string;
};

export function ProductCatalogPage({
  products,
  brands,
  query,
  categoryFilters,
  brandFilters,
  minPrice,
  maxPrice,
  inStockOnly,
  sort,
  categories,
  totalProducts,
  trustedSellerCount,
  categoryCount,
  resultLabel,
}: ProductCatalogPageProps) {
  const t = useTranslations("Catalog");
  const locale = useLocale();

  return (
    <main className={styles.catalogPage}>
      <nav className={styles.breadcrumbs} aria-label={t("breadcrumb.label")}>
        <Link href="/">{t("breadcrumb.home")}</Link>
        <span aria-hidden="true">/</span>
        <span aria-current="page">{t("breadcrumb.products")}</span>
      </nav>

      <header className={styles.catalogIntro}>
        <div className={styles.catalogIntroCopy}>
          <div className={styles.catalogEyebrowRow}>
            <span className={styles.catalogEyebrow}>{t("eyebrow")}</span>
            <span className={styles.previewDataBadge}>{t("previewData")}</span>
          </div>
          <h1>{t("title")}</h1>
          <p>{t("description")}</p>
        </div>
        <div className={styles.catalogStats}>
          <div className={styles.catalogStat}>
            <span className={styles.catalogStatIcon}><Shapes size={17} /></span>
            <strong>{totalProducts.toLocaleString(locale)}</strong>
            <small>{t("stats.products")}</small>
          </div>
          <div className={styles.catalogStat}>
            <span className={styles.catalogStatIcon}><ShieldCheck size={17} /></span>
            <strong>{trustedSellerCount.toLocaleString(locale)}</strong>
            <small>{t("stats.trustedSellers")}</small>
          </div>
          <div className={styles.catalogStat}>
            <span className={styles.catalogStatIcon}><Search size={17} /></span>
            <strong>{categoryCount.toLocaleString(locale)}</strong>
            <small>{t("stats.categories")}</small>
          </div>
        </div>
      </header>

      <div className={styles.catalogLayout}>
        <aside className={styles.catalogSidebar}>
          <CatalogFilters
            brands={brands}
            categories={categories}
            query={query}
            categoryFilters={categoryFilters}
            brandFilters={brandFilters}
            minPrice={minPrice}
            maxPrice={maxPrice}
            inStockOnly={inStockOnly}
            sort={sort}
          />
        </aside>

        <section className={styles.catalogResults} aria-labelledby="catalog-results-title">
          <div className={styles.resultsToolbar}>
            <div className={styles.resultsCopy}>
              <h2 id="catalog-results-title">{t("results.title")}</h2>
              <p>{resultLabel}</p>
              {query && (
                <span className={styles.activeSearchTerm}>
                  <Search size={13} />
                  {t("results.searchingFor", { query })}
                </span>
              )}
            </div>

            <form className={styles.sortForm} action={`/${locale}/products`} method="get">
              {query && <input type="hidden" name="q" value={query} />}
              {categoryFilters.map((category) => (
                <input type="hidden" name="category" value={category} key={category} />
              ))}
              {brandFilters.map((brand) => (
                <input type="hidden" name="brand" value={brand} key={brand} />
              ))}
              {minPrice !== undefined && <input type="hidden" name="minPrice" value={minPrice} />}
              {maxPrice !== undefined && <input type="hidden" name="maxPrice" value={maxPrice} />}
              {inStockOnly && <input type="hidden" name="inStock" value="1" />}
              <label htmlFor="catalog-sort">{t("sort.label")}</label>
              <select id="catalog-sort" name="sort" defaultValue={sort}>
                <option value="recommended">{t("sort.recommended")}</option>
                <option value="newest">{t("sort.newest")}</option>
                <option value="price-asc">{t("sort.priceLow")}</option>
                <option value="price-desc">{t("sort.priceHigh")}</option>
                <option value="rating">{t("sort.rating")}</option>
              </select>
              <button type="submit">{t("sort.apply")}</button>
            </form>
          </div>

          {products.length > 0 ? (
            <CatalogProductGrid key={products.map((product) => product.slug).join("|")} products={products} />
          ) : (
            <div className={styles.catalogEmptyState}>
              <span className={styles.emptyStateIcon}><Search size={25} /></span>
              <h3>{t("empty.title")}</h3>
              <p>{t("empty.description")}</p>
              <Link href="/products" className={styles.emptyResetLink}>
                {t("empty.clearFilters")}
              </Link>
            </div>
          )}
        </section>
      </div>
    </main>
  );
}
