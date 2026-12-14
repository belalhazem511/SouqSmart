"use client";

import { useDepartments, departmentUrl } from "../data/departments";
import deptStyles from "../../home/components/departments.module.css";
import { ChevronLeft, ChevronRight, ChevronDown, Home, Search, X } from "lucide-react";
import { useLocale, useTranslations } from "next-intl";
import { Link } from "@/i18n/navigation";
import { CatalogFilters, type FacetCounts } from "./CatalogFilters";
import { CatalogProductGrid } from "./CatalogProductGrid";
import type { CatalogProduct, CatalogSort, ProductCategory } from "../data/products.data";
import styles from "../catalog-reference.module.css";

type ProductCatalogPageProps = {
  products: CatalogProduct[];
  brands: string[];
  sellers: string[];
  sellerFilters: string[];
  protocolFilters: string[];
  hubFilters: string[];
  query: string;
  categoryFilters: ProductCategory[];
  brandFilters: string[];
  minPrice?: number;
  maxPrice?: number;
  inStockOnly: boolean;
  sort: CatalogSort;
  categories: ProductCategory[];
  resultLabel: string;
  page: number;
  pageCount: number;
  counts: FacetCounts;
  priceBounds: [number, number];
};

export function ProductCatalogPage(props: ProductCatalogPageProps) {
  const {
    products,
    brands,
    sellers,
    sellerFilters,
    protocolFilters,
    hubFilters,
    query,
    categoryFilters,
    brandFilters,
    minPrice,
    maxPrice,
    inStockOnly,
    sort,
    categories,
    resultLabel,
    page,
    pageCount,
    counts,
    priceBounds,
  } = props;
  const t = useTranslations("Catalog");
  const locale = useLocale();
  const market = useTranslations("Market");
  const menu = useDepartments();
  const selections = [
    ...categoryFilters.map((value) => ({
      key: "category",
      value,
      label: t(`reference.categories.${value}`),
    })),
    ...brandFilters.map((value) => ({ key: "brand", value, label: value })),
    ...sellerFilters.map((value) => ({ key: "seller", value, label: value })),
    ...protocolFilters.map((value) => ({ key: "protocol", value, label: value })),
    ...hubFilters.map((value) => ({
      key: "hub",
      value,
      label: `${t("filters.needsHub")}: ${t(`filters.${value}`)}`,
    })),
  ];
  function paramsFor(omit?: { key: string; value: string }) {
    const params = new URLSearchParams();
    if (query) params.set("q", query);
    if (minPrice !== undefined) params.set("minPrice", String(minPrice));
    if (maxPrice !== undefined) params.set("maxPrice", String(maxPrice));
    if (inStockOnly) params.set("inStock", "1");
    if (sort !== "recommended") params.set("sort", sort);
    selections.forEach((item) => {
      if (item.key !== omit?.key || item.value !== omit?.value) params.append(item.key, item.value);
    });
    return params;
  }
  const hrefFor = (params: URLSearchParams) => `/products${params.size ? `?${params}` : ""}`;
  function pageHref(next: number) {
    const params = paramsFor();
    if (next > 1) params.set("page", String(next));
    return hrefFor(params);
  }
  const visiblePages = Array.from(
    { length: Math.min(pageCount, 3) },
    (_, index) => Math.max(1, Math.min(page - 1, pageCount - 2)) + index,
  );
  const hasFilters =
    selections.length > 0 ||
    minPrice !== undefined ||
    maxPrice !== undefined ||
    inStockOnly ||
    query;
  return (
    <div className={styles.page} data-reference-screen="catalog">
      <nav className={styles.breadcrumbs} aria-label={t("breadcrumb.label")}>
        <Link href="/">
          <Home size={15} fill="currentColor" />
          {t("breadcrumb.home")}
        </Link>
        <span aria-hidden="true">/</span>
        <span aria-current="page">{t("breadcrumb.products")}</span>
      </nav>
      <h1 className={styles.title}>{t("reference.title")}</h1>
      <nav className={deptStyles.links} aria-label={market("title")}>
        <Link aria-current={!categoryFilters.length} href="/products">
          {market("all")}
        </Link>
        {menu.map((entry) => (
          <Link
            key={entry.id}
            aria-current={
              categoryFilters.length === entry.categories.length &&
              entry.categories.every((value) => categoryFilters.includes(value))
            }
            href={departmentUrl(entry)}
          >
            {locale === "ar" ? entry.ar : entry.en}
          </Link>
        ))}
      </nav>
      <span className={styles.srOnly}>{t("previewData")}</span>
      <div className={styles.toolbar}>
        <div className={styles.toolbarLeft}>
          <strong>{resultLabel}</strong>
          {selections.map((item) => (
            <Link
              key={`${item.key}:${item.value}`}
              className={styles.chip}
              href={hrefFor(paramsFor(item))}
              aria-label={`${t("filters.remove")}: ${item.label}`}
            >
              {item.label}
              <X size={14} />
            </Link>
          ))}
          {query && (
            <span className={styles.chip}>
              <Search size={14} />
              {query}
            </span>
          )}
          {hasFilters && (
            <Link href="/products" className={styles.clear}>
              {t("reference.clear")}
            </Link>
          )}
        </div>
        <form action={`/${locale}/products`} method="get" className={styles.sort}>
          {Array.from(paramsFor())
            .filter(([key]) => key !== "sort")
            .map(([key, value]) => (
              <input key={`${key}:${value}`} type="hidden" name={key} value={value} />
            ))}
          <label htmlFor="catalog-sort">{t("reference.sortBy")}</label>
          <div className={styles.selectWrap}>
            <select
              id="catalog-sort"
              name="sort"
              defaultValue={sort}
              onChange={(event) => event.currentTarget.form?.requestSubmit()}
            >
              <option value="recommended">{t("reference.bestMatch")}</option>
              <option value="newest">{t("sort.newest")}</option>
              <option value="price-asc">{t("sort.priceLow")}</option>
              <option value="price-desc">{t("sort.priceHigh")}</option>
              <option value="rating">{t("sort.rating")}</option>
            </select>
            <ChevronDown size={15} aria-hidden="true" />
          </div>
        </form>
      </div>
      <div className={styles.layout}>
        <CatalogFilters
          key={paramsFor().toString()}
          {...{
            brands,
            sellers,
            sellerFilters,
            protocolFilters,
            hubFilters,
            categories,
            query,
            categoryFilters,
            brandFilters,
            minPrice,
            maxPrice,
            inStockOnly,
            sort,
            counts,
            priceBounds,
          }}
        />
        <section className={styles.results} aria-label={t("results.title")}>
          {products.length ? (
            <>
              <CatalogProductGrid
                key={products.map((product) => product.slug).join("|")}
                products={products}
                compact
                referenceCatalog
              />
              {pageCount > 1 && (
                <nav className={styles.pagination} aria-label={t("reference.pagination")}>
                  {page > 1 ? (
                    <Link href={pageHref(page - 1)}>
                      <ChevronLeft size={15} />
                      {t("reference.previous")}
                    </Link>
                  ) : (
                    <span aria-disabled="true">
                      <ChevronLeft size={15} />
                      {t("reference.previous")}
                    </span>
                  )}
                  {visiblePages.map((value) => (
                    <Link
                      key={value}
                      href={pageHref(value)}
                      aria-current={value === page ? "page" : undefined}
                    >
                      {value}
                    </Link>
                  ))}
                  {page < pageCount ? (
                    <Link href={pageHref(page + 1)}>
                      {t("reference.next")}
                      <ChevronRight size={15} />
                    </Link>
                  ) : (
                    <span aria-disabled="true">
                      {t("reference.next")}
                      <ChevronRight size={15} />
                    </span>
                  )}
                </nav>
              )}
            </>
          ) : (
            <div className={styles.empty}>
              <Search size={25} />
              <h3>{t("empty.title")}</h3>
              <p>{t("empty.description")}</p>
              <Link href="/products">{t("empty.clearFilters")}</Link>
            </div>
          )}
        </section>
      </div>
    </div>
  );
}
