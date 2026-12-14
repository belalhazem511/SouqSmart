"use client";

import { useEffect, useState } from "react";
import { Scale } from "lucide-react";
import { useTranslations } from "next-intl";
import { type CatalogProduct } from "../data/products.data";
import styles from "../products.module.css";
import referenceStyles from "../catalog-reference.module.css";

import { CatalogProductCard } from "./catalog/CatalogProductCard";
import { ProductCompareDialog } from "./catalog/ProductCompareDialog";
type CatalogProductGridProps = {
  products: CatalogProduct[];
  className?: string;
  preferredSeller?: string;
  compact?: boolean;
  referenceCatalog?: boolean;
};

export function CatalogProductGrid({
  products,
  className,
  preferredSeller,
  compact = false,
  referenceCatalog = false,
}: CatalogProductGridProps) {
  const t = useTranslations("Catalog.compare");
  const [selectedSlugs, setSelectedSlugs] = useState<string[]>([]);
  const [isCompareOpen, setIsCompareOpen] = useState(false);
  const selectedProducts = products.filter((product) => selectedSlugs.includes(product.slug));

  useEffect(() => {
    if (!isCompareOpen) {
      return;
    }

    function handleKeyDown(event: KeyboardEvent) {
      if (event.key === "Escape") {
        setIsCompareOpen(false);
      }
    }

    window.addEventListener("keydown", handleKeyDown);
    return () => window.removeEventListener("keydown", handleKeyDown);
  }, [isCompareOpen]);

  function toggleCompare(slug: string) {
    setSelectedSlugs((current) => {
      if (current.includes(slug)) {
        return current.filter((selectedSlug) => selectedSlug !== slug);
      }

      if (current.length >= 3) {
        return current;
      }

      return [...current, slug];
    });
  }

  return (
    <>
      <div
        className={`${referenceCatalog ? referenceStyles.grid : styles.catalogGrid} ${className ?? ""}`}
      >
        {products.map((product) => (
          <CatalogProductCard
            key={product.slug}
            product={product}
            selected={selectedSlugs.includes(product.slug)}
            compareDisabled={selectedSlugs.length >= 3}
            onToggleCompare={toggleCompare}
            preferredSeller={preferredSeller}
            compact={compact}
            referenceCatalog={referenceCatalog}
          />
        ))}
      </div>

      {selectedSlugs.length > 0 && (
        <div className={styles.compareTray} aria-live="polite">
          <div className={styles.compareTrayCopy}>
            <span className={styles.compareTrayIcon}>
              <Scale size={18} />
            </span>
            <strong>{t("selectedCount", { count: selectedSlugs.length })}</strong>
            <small>{t("selectionHint")}</small>
          </div>
          <div className={styles.compareTrayActions}>
            <button
              type="button"
              className={styles.clearCompareButton}
              onClick={() => setSelectedSlugs([])}
            >
              {t("clear")}
            </button>
            <button
              type="button"
              className={styles.openCompareButton}
              onClick={() => setIsCompareOpen(true)}
              disabled={selectedSlugs.length < 2}
            >
              {t("compareNow")}
              <span>{selectedSlugs.length}</span>
            </button>
          </div>
        </div>
      )}

      {isCompareOpen && selectedProducts.length >= 2 && (
        <ProductCompareDialog
          products={selectedProducts}
          onClose={() => setIsCompareOpen(false)}
          preferredSeller={preferredSeller}
        />
      )}
    </>
  );
}
