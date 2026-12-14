"use client";

import { formatPrice } from "../../../customer-experience/utils/format-price";
import { X } from "lucide-react";
import { useLocale, useTranslations } from "next-intl";
import { isProductInStock, type CatalogProduct } from "../../data/products.data";
import styles from "../../products.module.css";

import { getPreferredOffer } from "./preferredOffer";
export function ProductCompareDialog({
  products,
  onClose,
  preferredSeller,
}: {
  products: CatalogProduct[];
  onClose: () => void;
  preferredSeller?: string;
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
        formatPrice(getPreferredOffer(product, preferredSeller).price, locale),
    },
    {
      label: t("rating"),
      value: (product: CatalogProduct) => `${product.rating.toFixed(1)} / 5`,
    },
    {
      label: t("seller"),
      value: (product: CatalogProduct) => getPreferredOffer(product, preferredSeller).sellerName,
    },
    {
      label: t("otherOffers"),
      value: (product: CatalogProduct) =>
        product.offers
          .filter((offer) => offer.id !== getPreferredOffer(product, preferredSeller).id)
          .map(
            (offer) =>
              `${offer.sellerName}: ${formatPrice(offer.price, locale)} (${offer.inStock ? cardT("inStock") : cardT("outOfStock")})`,
          )
          .join(" · ") || t("noOtherOffers"),
    },
    {
      label: t("availability"),
      value: (product: CatalogProduct) => {
        const offer = getPreferredOffer(product, preferredSeller);
        return (preferredSeller ? offer.inStock : isProductInStock(product))
          ? cardT("inStock")
          : cardT("outOfStock");
      },
    },
    {
      label: t("connectivity"),
      value: (product: CatalogProduct) => product.connectivity,
    },
    {
      label: t("hubRequired"),
      value: (product: CatalogProduct) => (product.hubRequired ? t("yes") : t("no")),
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
                    <span className={styles.compareProductName}>
                      {itemT(`${product.messageKey}.title`)}
                    </span>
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
