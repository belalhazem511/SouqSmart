"use client";

import { useState } from "react";
import { FileText, Minus, Plus, ShoppingCart, CheckCircle2 } from "lucide-react";
import { useLocale, useTranslations } from "next-intl";
import { Button } from "@souq-smart/ui";
import { useRouter } from "@/i18n/navigation";
import { useCustomerExperience } from "@/features/customer-experience/state/CustomerExperienceProvider";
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

export function ProductPurchasePanel({ product, defaultOffer }: ProductPurchasePanelProps) {
  const t = useTranslations("Catalog.detail");
  const locale = useLocale();
  const [quantity, setQuantity] = useState(1);
  const [selectedVariantId, setSelectedVariantId] = useState(product.variants?.[0]?.id ?? "");
  const [selectedColor, setSelectedColor] = useState(product.colors?.[0] ?? "black");
  const [feedback, setFeedback] = useState<"cart" | "quotation" | null>(null);
  const router = useRouter();
  const { addCartItem, addQuotationProduct } = useCustomerExperience();
  const selectedVariant = product.variants?.find((variant) => variant.id === selectedVariantId);
  const price = selectedVariant?.price ?? defaultOffer.price;
  const isAvailable = defaultOffer.inStock;

  function handleAddToCart() {
    if (!isAvailable) return;
    addCartItem({
      productSlug: product.slug,
      sellerOfferId: defaultOffer.id,
      quantity,
      unitPrice: price,
      variantId: selectedVariantId || undefined,
      color: product.colors?.length ? selectedColor : undefined,
    });
    setFeedback("cart");
  }

  function handleAddToQuotation() {
    addQuotationProduct(product.slug);
    setFeedback("quotation");
    router.push("/quotations/new");
  }

  return (
    <section className={styles.purchasePanel} aria-label={t("purchaseOptions")}>
      <div className={styles.purchasePriceRow}>
        <strong>{formatPrice(price, locale)}</strong>
        <span
          className={`${styles.stockLabel} ${isAvailable ? styles.stockAvailable : styles.stockUnavailable}`}
        >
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
          disabled={!isAvailable}
          onClick={handleAddToCart}
          title={!isAvailable ? t("outOfStock") : t("addToCart")}
        >
          <ShoppingCart size={17} />
          {t("addToCart")}
        </Button>
        <Button
          className={styles.purchaseSecondaryButton}
          variant="outline"
          size="lg"
          onClick={handleAddToQuotation}
          title={t("addToQuotation")}
        >
          <FileText size={17} />
          {t("addToQuotation")}
        </Button>
      </div>
      {feedback === "cart" && (
        <p className={styles.purchaseNote} role="status">
          <CheckCircle2 size={14} /> {t("addedToCart")}
        </p>
      )}
      {feedback === "quotation" && (
        <p className={styles.purchaseNote} role="status">
          <CheckCircle2 size={14} /> {t("addedToQuotation")}
        </p>
      )}
    </section>
  );
}
