import { matchesQuery } from "@/features/products/data/search";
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
  const [t, translate] = await Promise.all([getTranslations("Catalog"), getTranslations()]);

  const query = firstValue(params.q).trim();
  const brands = getCatalogBrands();
  const categoryFilters = listValues(params.category).filter(isCategory);
  const brandFilters = listValues(params.brand).filter((brand) => brands.includes(brand));
  const sellers = [
    ...new Set(
      productCatalog.flatMap((product) => product.offers.map((offer) => offer.sellerName)),
    ),
  ].sort();
  const sellerFilters = listValues(params.seller).filter((seller) => sellers.includes(seller));
  const protocols = ["Zigbee", "Wi-Fi", "Bluetooth", "Ethernet", "Wired", "RFID"] as const;
  const protocolFilters = listValues(params.protocol).filter((protocol) =>
    protocols.some((option) => option === protocol),
  );
  const hubFilters = listValues(params.hub).filter((value) => value === "yes" || value === "no");
  const minPrice = parsePrice(firstValue(params.minPrice));
  const maxPrice = parsePrice(firstValue(params.maxPrice));
  const inStockOnly = firstValue(params.inStock) === "1";
  const requestedSort = firstValue(params.sort);
  const sort: CatalogSort = isSort(requestedSort) ? requestedSort : "recommended";
  const filteredProducts = productCatalog.filter((product) => {
    const defaultOffer = getDefaultOffer(product);
    if (query && !matchesQuery(product, query, translate)) return false;

    if (categoryFilters.length > 0 && !categoryFilters.includes(product.category)) {
      return false;
    }

    if (brandFilters.length > 0 && !brandFilters.includes(product.brand)) {
      return false;
    }

    if (
      sellerFilters.length &&
      !product.offers.some((offer) => sellerFilters.includes(offer.sellerName))
    )
      return false;
    const supportedProtocols = [
      product.connectivity,
      ...product.specs.filter((spec) => spec.key === "protocols").map((spec) => spec.value),
    ]
      .join(" ")
      .toLowerCase();
    if (
      protocolFilters.length &&
      !protocolFilters.some((protocol) => supportedProtocols.includes(protocol.toLowerCase()))
    )
      return false;
    if (hubFilters.length && !hubFilters.includes(product.hubRequired ? "yes" : "no")) return false;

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

  const counts: Record<string, Record<string, number>> = {
    category: {},
    brand: {},
    seller: {},
    protocol: {},
    hub: {},
  };
  function increment(group: string, value: string) {
    counts[group][value] = (counts[group][value] ?? 0) + 1;
  }
  for (const product of productCatalog) {
    increment("category", product.category);
    increment("brand", product.brand);
    for (const seller of new Set(product.offers.map((offer) => offer.sellerName)))
      increment("seller", seller);
    const supported = [
      product.connectivity,
      ...product.specs.filter((spec) => spec.key === "protocols").map((spec) => spec.value),
    ]
      .join(" ")
      .toLowerCase();
    for (const protocol of protocols)
      if (supported.includes(protocol.toLowerCase())) increment("protocol", protocol);
    increment("hub", product.hubRequired ? "yes" : "no");
  }
  const prices = productCatalog.map((product) => getDefaultOffer(product).price);
  const floor = Math.min(300, ...prices);
  const ceiling = Math.max(6000, ...prices, floor + 1);
  const pageSize = 9;
  const pageCount = Math.max(1, Math.ceil(sortedProducts.length / pageSize));
  const requestedPage = Number(firstValue(params.page));
  const page = Number.isSafeInteger(requestedPage)
    ? Math.max(1, Math.min(pageCount, requestedPage))
    : 1;

  return (
    <ProductCatalogPage
      products={sortedProducts.slice((page - 1) * pageSize, page * pageSize)}
      page={page}
      pageCount={pageCount}
      counts={counts}
      priceBounds={[floor, ceiling]}
      brands={brands}
      sellers={sellers}
      sellerFilters={sellerFilters}
      protocolFilters={protocolFilters}
      hubFilters={hubFilters}
      query={query}
      categoryFilters={categoryFilters}
      brandFilters={brandFilters}
      minPrice={minPrice}
      maxPrice={maxPrice}
      inStockOnly={inStockOnly}
      sort={sort}
      categories={[...productCategories]}
      resultLabel={t("reference.resultCount", { count: sortedProducts.length })}
    />
  );
}
