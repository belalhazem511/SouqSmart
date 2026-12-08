import type { Metadata } from "next";
import { Suspense } from "react";
import { getTranslations } from "next-intl/server";
import { ProductCatalogPage } from "@/features/products/components/ProductCatalogPage";
import styles from "@/features/products/products.module.css";
import {
  getCatalogBrands,
  getDefaultOffer,
  isProductInStock,
  productCatalog,
  productCategories,
  type CatalogSort,
  type ProductCategory,
} from "@/features/products/data/products.data";

type SearchParams = Record<string, string | string[] | undefined>;

type ProductsPageProps = {
  searchParams: Promise<SearchParams>;
};

function firstValue(value: string | string[] | undefined): string {
  return Array.isArray(value) ? (value[0] ?? "") : (value ?? "");
}

function listValues(value: string | string[] | undefined): string[] {
  if (Array.isArray(value)) {
    return value.filter(Boolean);
  }

  return value ? [value] : [];
}

function parsePrice(value: string): number | undefined {
  if (!value.trim()) {
    return undefined;
  }

  const parsed = Number(value);
  return Number.isFinite(parsed) && parsed >= 0 ? parsed : undefined;
}

function isCategory(value: string): value is ProductCategory {
  return productCategories.includes(value as ProductCategory);
}

function isSort(value: string): value is CatalogSort {
  return ["recommended", "price-asc", "price-desc", "rating", "newest"].includes(value);
}

export async function generateMetadata(): Promise<Metadata> {
  const t = await getTranslations("Catalog");

  return {
    title: t("metaTitle"),
    description: t("metaDescription"),
  };
}

function CatalogLoadingFallback() {
  return (
    <div className={styles.catalogLoading} aria-busy="true">
      <div className={styles.catalogLoadingIntro}>
        <span className={styles.catalogLoadingLineShort} />
        <span className={styles.catalogLoadingTitle} />
        <span className={styles.catalogLoadingLine} />
      </div>

      <div className={styles.catalogLoadingLayout}>
        <div className={styles.catalogLoadingFilters} />
        <div className={styles.catalogLoadingGrid}>
          {Array.from({ length: 6 }, (_, index) => (
            <div className={styles.catalogLoadingCard} key={index}>
              <span className={styles.catalogLoadingImage} />
              <span className={styles.catalogLoadingLine} />
              <span className={styles.catalogLoadingLineShort} />
            </div>
          ))}
        </div>
      </div>
    </div>
  );
}

export default function ProductsPage({ searchParams }: ProductsPageProps) {
  return (
    <Suspense fallback={<CatalogLoadingFallback />}>
      <ProductCatalogContent searchParams={searchParams} />
    </Suspense>
  );
}

async function ProductCatalogContent({ searchParams }: ProductsPageProps) {
  const params = await searchParams;
  const [t, itemT, categoryT] = await Promise.all([
    getTranslations("Catalog"),
    getTranslations("Catalog.items"),
    getTranslations("Catalog.categories"),
  ]);

  const query = firstValue(params.q).trim();
  const brands = getCatalogBrands();
  const categoryFilters = listValues(params.category).filter(isCategory);
  const brandFilters = listValues(params.brand).filter((brand) => brands.includes(brand));
  const minPrice = parsePrice(firstValue(params.minPrice));
  const maxPrice = parsePrice(firstValue(params.maxPrice));
  const inStockOnly = firstValue(params.inStock) === "1";
  const requestedSort = firstValue(params.sort);
  const sort: CatalogSort = isSort(requestedSort) ? requestedSort : "recommended";
  const normalizedQuery = query.toLocaleLowerCase();

  const filteredProducts = productCatalog.filter((product) => {
    const defaultOffer = getDefaultOffer(product);
    const localizedText = [
      itemT(`${product.messageKey}.title`),
      itemT(`${product.messageKey}.description`),
      product.brand,
      categoryT(product.category),
      defaultOffer.sellerName,
      ...product.offers.map((offer) => offer.sellerName),
    ]
      .join(" ")
      .toLocaleLowerCase();

    if (normalizedQuery && !localizedText.includes(normalizedQuery)) {
      return false;
    }

    if (categoryFilters.length > 0 && !categoryFilters.includes(product.category)) {
      return false;
    }

    if (brandFilters.length > 0 && !brandFilters.includes(product.brand)) {
      return false;
    }

    if (inStockOnly && !isProductInStock(product)) {
      return false;
    }

    if (minPrice !== undefined && defaultOffer.price < minPrice) {
      return false;
    }

    if (maxPrice !== undefined && defaultOffer.price > maxPrice) {
      return false;
    }

    return true;
  });

  const sortedProducts = [...filteredProducts].sort((first, second) => {
    if (sort === "price-asc") {
      return getDefaultOffer(first).price - getDefaultOffer(second).price;
    }

    if (sort === "price-desc") {
      return getDefaultOffer(second).price - getDefaultOffer(first).price;
    }

    if (sort === "rating") {
      return second.rating - first.rating;
    }

    if (sort === "newest") {
      return second.sortOrder - first.sortOrder;
    }

    const availabilityDifference =
      Number(isProductInStock(second)) - Number(isProductInStock(first));

    if (availabilityDifference !== 0) {
      return availabilityDifference;
    }

    return second.rating - first.rating;
  });

  return (
    <ProductCatalogPage
      products={sortedProducts}
      brands={brands}
      query={query}
      categoryFilters={categoryFilters}
      brandFilters={brandFilters}
      minPrice={minPrice}
      maxPrice={maxPrice}
      inStockOnly={inStockOnly}
      sort={sort}
      categories={[...productCategories]}
      totalProducts={productCatalog.length}
      trustedSellerCount={
        new Set(
          productCatalog.flatMap((product) =>
            product.offers
              .filter((offer) => offer.trusted)
              .map((offer) => offer.sellerName),
          ),
        ).size
      }
      categoryCount={productCategories.length}
      resultLabel={t("results.showing", { count: sortedProducts.length })}
    />
  );
}
