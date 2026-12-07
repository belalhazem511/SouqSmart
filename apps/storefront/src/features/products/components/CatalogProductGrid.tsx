"use client";

import Image from "next/image";
import { useEffect, useState } from "react";
import {
  ArrowUpRight,
  Check,
  Heart,
  Scale,
  Star,
  X,
} from "lucide-react";
import { useLocale, useTranslations } from "next-intl";
import { Link } from "@/i18n/navigation";
import { getDefaultOffer, isProductInStock, type CatalogProduct } from "../data/products.data";
import styles from "../products.module.css";

type CatalogProductGridProps = {
  products: CatalogProduct[];
};

function formatPrice(price: number, locale: string): string {
  return new Intl.NumberFormat(locale === "ar" ? "ar-EG" : "en-EG", {
    style: "currency",
    currency: "EGP",
    maximumFractionDigits: 0,
  }).format(price);
}

function CatalogProductCard({
  product,
  selected,
  compareDisabled,
  onToggleCompare,
}: {
  product: CatalogProduct;
  selected: boolean;
  compareDisabled: boolean;
  onToggleCompare: (slug: string) => void;
}) {
  const t = useTranslations("Catalog.card");
  const itemT = useTranslations("Catalog.items");
  const locale = useLocale();
  const [isSaved, setIsSaved] = useState(false);
  const offer = getDefaultOffer(product);
  const inStock = isProductInStock(product);

  return (
    <article className={styles.catalogCard}>
      <div className={styles.catalogCardVisual}>
        <Link href={`/products/${product.slug}`} className={styles.catalogImageLink}>
          <Image
            src={product.image}
            alt={itemT(`${product.messageKey}.title`)}
            width={520}
            height={380}
            className={styles.catalogProductImage}
          />
        </Link>

        {product.badge && (
          <span className={styles.catalogBadge}>{t(`badges.${product.badge}`)}</span>
        )}

        <button
          type="button"
          className={`${styles.catalogIconButton} ${styles.saveProductButton} ${isSaved ? styles.savedProductButton : ""}`}
          onClick={() => setIsSaved((current) => !current)}
          aria-label={isSaved ? t("removeFromWishlist") : t("saveProduct")}
          aria-pressed={isSaved}
        >
          <Heart size={18} fill={isSaved ? "currentColor" : "none"} />
        </button>

        <button
          type="button"
          className={`${styles.compareToggle} ${selected ? styles.compareToggleActive : ""}`}
          onClick={() => onToggleCompare(product.slug)}
          disabled={compareDisabled && !selected}
          aria-pressed={selected}
        >
          {selected ? <Check size={14} /> : <Scale size={14} />}
          <span>{selected ? t("selected") : t("compare")}</span>
        </button>
      </div>

      <div className={styles.catalogCardBody}>
        <div className={styles.catalogCardBrandRow}>
          <span className={styles.catalogBrand}>{product.brand}</span>
          <span className={`${styles.stockLabel} ${inStock ? styles.stockAvailable : styles.stockUnavailable}`}>
            <span aria-hidden="true" />
            {inStock ? t("inStock") : t("outOfStock")}
          </span>
        </div>

        <Link href={`/products/${product.slug}`} className={styles.catalogProductTitle}>
          {itemT(`${product.messageKey}.title`)}
        </Link>
        <p className={styles.catalogProductDescription}>
          {itemT(`${product.messageKey}.description`)}
        </p>

        <div className={styles.catalogRatingRow}>
          <span className={styles.catalogRating}>
            <Star size={14} fill="currentColor" />
            {product.rating.toFixed(1)}
          </span>
          <span>{t("reviewCount", { count: product.reviewCount })}</span>
          <span className={styles.ratingDivider} />
          <span>{t("soldCount", { count: product.soldCount.toLocaleString(locale) })}</span>
        </div>

        <div className={styles.catalogPriceRow}>
          <strong>{formatPrice(offer.price, locale)}</strong>
          <span>{t("soldBy", { seller: offer.sellerName })}</span>
        </div>

        <Link href={`/products/${product.slug}`} className={styles.viewProductLink}>
          {t("viewDetails")}
          <ArrowUpRight size={15} />
        </Link>
      </div>
    </article>
  );
}

function ProductCompareDialog({
  products,
  onClose,
}: {
  products: CatalogProduct[];
  onClose: () => void;
}) {
  const t = useTranslations("Catalog.compare");
  const cardT = useTranslations("Catalog.card");
  const itemT = useTranslations("Catalog.items");
  const locale = useLocale();
  const rows = [
    {
      label: t("brand"),
      value: (product: CatalogProduct) => product.brand,
    },
    {
      label: t("price"),
      value: (product: CatalogProduct) =>
        formatPrice(getDefaultOffer(product).price, locale),
    },
    {
      label: t("rating"),
      value: (product: CatalogProduct) => `${product.rating.toFixed(1)} / 5`,
    },
    {
      label: t("seller"),
      value: (product: CatalogProduct) => getDefaultOffer(product).sellerName,
    },
    {
      label: t("otherOffers"),
      value: (product: CatalogProduct) =>
        product.offers
          .filter((offer) => offer.id !== getDefaultOffer(product).id)
          .map((offer) =>
            `${offer.sellerName}: ${formatPrice(offer.price, locale)} (${offer.inStock ? cardT("inStock") : cardT("outOfStock")})`,
          )
          .join(" · ") || t("noOtherOffers"),
    },
    {
      label: t("availability"),
      value: (product: CatalogProduct) =>
        isProductInStock(product) ? cardT("inStock") : cardT("outOfStock"),
    },
    {
      label: t("connectivity"),
      value: (product: CatalogProduct) => product.connectivity,
    },
    {
      label: t("hubRequired"),
      value: (product: CatalogProduct) =>
        product.hubRequired ? t("yes") : t("no"),
    },
  ];

  return (
    <div className={styles.compareOverlay}>
      <button
        type="button"
        className={styles.compareBackdrop}
        aria-label={t("close")}
        onClick={onClose}
      />
      <section
        className={styles.compareDialog}
        role="dialog"
        aria-modal="true"
        aria-labelledby="compare-title"
      >
        <div className={styles.compareDialogHeader}>
          <div>
            <span className={styles.catalogEyebrow}>{t("eyebrow")}</span>
            <h2 id="compare-title">{t("title")}</h2>
          </div>
          <button
            type="button"
            className={styles.catalogIconButton}
            onClick={onClose}
            aria-label={t("close")}
            autoFocus
          >
            <X size={19} />
          </button>
        </div>

        <div className={styles.compareTableWrap}>
          <table className={styles.compareTable}>
            <thead>
              <tr>
                <th scope="col">{t("feature")}</th>
                {products.map((product) => (
                  <th scope="col" key={product.slug}>
                    <span className={styles.compareProductName}>{itemT(`${product.messageKey}.title`)}</span>
                  </th>
                ))}
              </tr>
            </thead>
            <tbody>
              {rows.map((row) => (
                <tr key={row.label}>
                  <th scope="row">{row.label}</th>
                  {products.map((product) => (
                    <td key={product.slug}>{row.value(product)}</td>
                  ))}
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      </section>
    </div>
  );
}

export function CatalogProductGrid({ products }: CatalogProductGridProps) {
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
      <div className={styles.catalogGrid}>
        {products.map((product) => (
          <CatalogProductCard
            key={product.slug}
            product={product}
            selected={selectedSlugs.includes(product.slug)}
            compareDisabled={selectedSlugs.length >= 3}
            onToggleCompare={toggleCompare}
          />
        ))}
      </div>

      {selectedSlugs.length > 0 && (
        <div className={styles.compareTray} aria-live="polite">
          <div className={styles.compareTrayCopy}>
            <span className={styles.compareTrayIcon}><Scale size={18} /></span>
            <strong>{t("selectedCount", { count: selectedSlugs.length })}</strong>
            <small>{t("selectionHint")}</small>
          </div>
          <div className={styles.compareTrayActions}>
            <button type="button" className={styles.clearCompareButton} onClick={() => setSelectedSlugs([])}>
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
        <ProductCompareDialog products={selectedProducts} onClose={() => setIsCompareOpen(false)} />
      )}
    </>
  );
}
