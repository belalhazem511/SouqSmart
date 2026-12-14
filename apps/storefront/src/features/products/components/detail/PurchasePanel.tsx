"use client";

import {
  ArrowRight,
  BadgeCheck,
  FileText,
  Info,
  Minus,
  Plus,
  RotateCcw,
  ShieldCheck,
  ShoppingCart,
  Star,
  Store,
  Truck,
} from "lucide-react";
import { Link } from "@/i18n/navigation";
import styles from "../../product-detail-reference.module.css";

import { type ProductDetailsModel } from "./useProductDetails";
export function PurchasePanel({ model }: { model: ProductDetailsModel }) {
  const {
    product,
    t,
    categoryT,
    locale,
    offer,
    quantity,
    setQuantity,
    feedback,

    isSwitch,
    storeSlug,
    addToCart,
    addToQuotation,
  } = model;
  return (
    <>
      <aside className={styles.sellerColumn}>
        <section className={styles.seller}>
          <strong>{t("soldBy")}</strong>
          <div className={styles.sellerName}>
            <b>{offer.sellerName}</b>
            {offer.trusted && (
              <span className={styles.badge}>
                <BadgeCheck size={17} />
                {t("trustedSeller")}
              </span>
            )}
          </div>
          <div className={styles.sellerMeta}>
            <Star size={16} fill="currentColor" className={styles.gold} />
            <strong>{offer.sellerRating.toFixed(1)}</strong>
            <span>{t("sellerRating")}</span>
            <i />
            <Link href={`/companies/${storeSlug}`}>
              <Store size={17} />
              {t("viewStore")}
              <ArrowRight size={16} />
            </Link>
          </div>
        </section>
        <section className={styles.purchase}>
          <div className={styles.notice}>
            <Info size={20} />
            <div>
              <strong>
                {product.department ? categoryT(product.category) : t("hubRequirement")}
              </strong>
              <p>
                {product.department
                  ? locale === "ar"
                    ? "منتج تجريبي. راجع المواصفات مع المورّد قبل الشراء."
                    : "Sample listing. Confirm specifications with the supplier before purchase."
                  : product.hubRequired
                    ? t("hubRequiredDescription")
                    : t(isSwitch ? "switchHubDescription" : "noHubRequiredDescription")}
              </p>
            </div>
          </div>
          <label className={styles.quantityLabel}>{t("quantity")}</label>
          <div className={styles.buyRow}>
            <div className={styles.quantity}>
              <button
                type="button"
                aria-label={t("decreaseQuantity")}
                onClick={() => setQuantity((n) => Math.max(1, n - 1))}
                disabled={quantity === 1}
              >
                <Minus size={18} />
              </button>
              <output>{quantity}</output>
              <button
                type="button"
                aria-label={t("increaseQuantity")}
                onClick={() => setQuantity((n) => Math.min(10, n + 1))}
                disabled={quantity === 10}
              >
                <Plus size={18} />
              </button>
            </div>
            <button
              type="button"
              className={styles.cart}
              disabled={!offer.inStock}
              onClick={addToCart}
            >
              <ShoppingCart size={24} />
              {t("addToCart")}
            </button>
          </div>
          <button type="button" className={styles.quotation} onClick={addToQuotation}>
            <FileText size={18} />
            {t("addToQuotation")}
          </button>
          {feedback && (
            <span className={styles.feedback} role="status">
              {t("addedToCart")}
            </span>
          )}
          <div className={styles.services}>
            {[
              {
                Icon: Truck,
                title: t("delivery"),
                sub: `${offer.deliveryDays} ${t("businessDays")}`,
              },
              { Icon: RotateCcw, title: t("returns"), sub: t("returnWindow") },
              { Icon: ShieldCheck, title: t("warranty"), sub: t("warrantyPeriod") },
            ].map(({ Icon, title, sub }) => (
              <div key={title}>
                <Icon size={25} />
                <strong>{title}</strong>
                <span>{sub}</span>
              </div>
            ))}
          </div>
        </section>
      </aside>
    </>
  );
}
