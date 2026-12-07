"use client";

import { useState } from "react";
import { FileText, Minus, Plus, ShoppingCart } from "lucide-react";
import { useLocale, useTranslations } from "next-intl";
import { Button } from "@souq-smart/ui";
import type { CatalogProduct, SellerOffer } from "../data/products.data";
import styles from "../products.module.css";

type ProductPurchasePanelProps = {
  product: CatalogProduct;
  defaultOffer: SellerOffer;
};

function formatPrice(price: number, locale: string): string {
  return new Intl.NumberFormat(locale === "ar" ? "ar-EG" : "en-EG", {
    style: "currency",
    currency: "EGP",
    maximumFractionDigits: 0,
  }).format(price);
}

export function ProductPurchasePanel({
  product,
  defaultOffer,
}: ProductPurchasePanelProps) {
  const t = useTranslations("Catalog.detail");
  const locale = useLocale();
  const [quantity, setQuantity] = useState(1);
  const [selectedVariantId, setSelectedVariantId] = useState(product.variants?.[0]?.id ?? "");
  const [selectedColor, setSelectedColor] = useState(product.colors?.[0] ?? "black");
  const selectedVariant = product.variants?.find((variant) => variant.id === selectedVariantId);
  const price = selectedVariant?.price ?? defaultOffer.price;
  const isAvailable = defaultOffer.inStock;

  return (
    <section className={styles.purchasePanel} aria-label={t("purchaseOptions")}>
      <div className={styles.purchasePriceRow}>
        <strong>{formatPrice(price, locale)}</strong>
        <span className={`${styles.stockLabel} ${isAvailable ? styles.stockAvailable : styles.stockUnavailable}`}>
          <span aria-hidden="true" />
          {isAvailable ? t("inStock") : t("outOfStock")}
        </span>
      </div>

      {product.variants && product.variants.length > 0 && (
        <fieldset className={styles.purchaseOptionGroup}>
          <legend>{t("variants")}</legend>
          <div className={styles.variantOptions}>
            {product.variants.map((variant) => (
              <button
                type="button"
                key={variant.id}
                className={`${styles.variantOption} ${selectedVariantId === variant.id ? styles.variantOptionActive : ""}`}
                onClick={() => setSelectedVariantId(variant.id)}
                aria-pressed={selectedVariantId === variant.id}
              >
                <strong>{t(`variantNames.${variant.labelKey}`)}</strong>
                <span>{formatPrice(variant.price, locale)}</span>
              </button>
            ))}
          </div>
        </fieldset>
      )}

      {product.colors && product.colors.length > 0 && (
        <fieldset className={styles.purchaseOptionGroup}>
          <legend>{t("color")}</legend>
          <div className={styles.colorOptions}>
            {product.colors.map((color) => (
              <button
                type="button"
                key={color}
                className={`${styles.colorOption} ${selectedColor === color ? styles.colorOptionActive : ""}`}
                onClick={() => setSelectedColor(color)}
                aria-pressed={selectedColor === color}
              >
                <span className={styles.colorSwatch} data-color={color} />
                {t(`colors.${color}`)}
              </button>
            ))}
          </div>
        </fieldset>
      )}

      <div className={styles.quantityRow}>
        <span>{t("quantity")}</span>
        <div className={styles.quantityControl}>
          <button
            type="button"
            onClick={() => setQuantity((current) => Math.max(1, current - 1))}
            aria-label={t("decreaseQuantity")}
            disabled={quantity <= 1}
          >
            <Minus size={15} />
          </button>
          <output aria-live="polite">{quantity}</output>
          <button
            type="button"
            onClick={() => setQuantity((current) => Math.min(10, current + 1))}
            aria-label={t("increaseQuantity")}
            disabled={quantity >= 10}
          >
            <Plus size={15} />
          </button>
        </div>
      </div>

      <div className={styles.purchaseActions}>
        <Button
          className={styles.purchasePrimaryButton}
          variant="primary"
          size="lg"
          disabled
          title={t("comingSoon")}
        >
          <ShoppingCart size={17} />
          {t("addToCart")}
        </Button>
        <Button
          className={styles.purchaseSecondaryButton}
          variant="outline"
          size="lg"
          disabled
          title={t("comingSoon")}
        >
          <FileText size={17} />
          {t("addToQuotation")}
        </Button>
      </div>
      <p className={styles.purchaseNote}>{t("comingSoon")}</p>
    </section>
  );
}
