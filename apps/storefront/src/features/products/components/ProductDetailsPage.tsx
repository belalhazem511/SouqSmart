"use client";

import { ChevronRight } from "lucide-react";
import { Link } from "@/i18n/navigation";
import { type CatalogProduct } from "../data/products.data";
import styles from "../product-detail-reference.module.css";

import { useProductDetails } from "./detail/useProductDetails";
import { ProductGallery } from "./detail/ProductGallery";
import { ProductOptions } from "./detail/ProductOptions";
import { PurchasePanel } from "./detail/PurchasePanel";
import { ProductTabs } from "./detail/ProductTabs";
export function ProductDetailsPage({ product }: { product: CatalogProduct }) {
  const model = useProductDetails({ product });
  const { t, categoryT, title } = model;
  return (
    <main className={styles.page}>
      <nav className={styles.breadcrumb} aria-label={t("breadcrumbLabel")}>
        <Link href="/">{t("home")}</Link>
        <ChevronRight size={14} />
        <Link href={`/products?category=${product.category}`}>{categoryT(product.category)}</Link>
        <ChevronRight size={14} />
        <span aria-current="page">{title}</span>
      </nav>
      <div className={styles.top}>
        <ProductGallery model={model} />
        <ProductOptions model={model} />
        <PurchasePanel model={model} />
      </div>
      <ProductTabs model={model} />
    </main>
  );
}
