"use client";

import Image from "@/components/media/DemoImage";
import { BadgeCheck, CheckCircle2 } from "lucide-react";
import styles from "../../product-detail-reference.module.css";

import { type ProductDetailsModel } from "./useProductDetails";
import { Stars } from "./Stars";
export function ProductOptions({ model }: { model: ProductDetailsModel }) {
  const {
    product,
    t,
    cardT,
    itemT,
    locale,
    offer,
    variants,
    variantId,
    setVariantId,
    color,
    setColor,

    price,
    title,
    isSwitch,
    brandLogo,
    money,
    features,
  } = model;
  return (
    <>
      <section className={styles.summary}>
        <div className={styles.brandRow}>
          {brandLogo ? (
            <Image
              src={`/images/home/reference/${brandLogo}.webp`}
              alt={product.brand}
              width={116}
              height={37}
              className={styles.brandLogo}
            />
          ) : (
            <strong className={styles.brandText}>{product.brand}</strong>
          )}
          {product.badge === "officialBrand" && (
            <span className={styles.badge}>
              <BadgeCheck size={18} />
              {cardT("badges.officialBrand")}
            </span>
          )}
        </div>
        <h1>{title}</h1>
        <p className={styles.description}>
          {isSwitch ? t("switchDescription") : itemT(`${product.messageKey}.description`)}
        </p>
        <div className={styles.rating}>
          <Stars count={Math.floor(product.rating)} />
          <strong>{product.rating.toFixed(1)}</strong>
          <span>({t("reviewCount", { count: product.reviewCount })})</span>
          <i />
          <strong className={styles.sold}>
            {t("soldCount", { count: product.soldCount.toLocaleString(locale) })}
          </strong>
        </div>
        <div className={styles.priceRow}>
          <strong>{money(price)}</strong>
          <span className={`${styles.stock} ${!offer.inStock ? styles.unavailable : ""}`}>
            <CheckCircle2 size={15} />
            {offer.inStock ? t("inStock") : t("outOfStock")}
          </span>
        </div>
        <div className={styles.features}>
          {features.map(({ Icon, label }) => (
            <div key={label}>
              <Icon size={25} />
              <span
                className={
                  label === product.connectivity && isSwitch ? styles.wifiLabel : undefined
                }
              >
                {label === product.connectivity && isSwitch ? (
                  <>
                    Wi-Fi
                    <br />
                    2.4 GHz
                  </>
                ) : (
                  label
                )}
              </span>
            </div>
          ))}
        </div>
        {variants.length > 0 && (
          <fieldset className={styles.options}>
            <legend>{t("variants")}</legend>
            <div className={styles.variantGrid}>
              {variants.map((v) => (
                <button
                  type="button"
                  key={v.id}
                  className={`${styles.variant} ${v.id === variantId ? styles.variantActive : ""}`}
                  aria-pressed={v.id === variantId}
                  onClick={() => setVariantId(v.id)}
                >
                  <i />
                  <span>
                    <strong>{t(`variantNames.${v.labelKey}`)}</strong>
                    <span>{money(v.price)}</span>
                  </span>
                </button>
              ))}
            </div>
          </fieldset>
        )}
        {!!product.colors?.length && (
          <fieldset className={styles.options}>
            <legend>{t("color")}</legend>
            <div className={styles.colors}>
              {product.colors.map((c) => (
                <button
                  type="button"
                  key={c}
                  aria-pressed={color === c}
                  onClick={() => setColor(c)}
                >
                  <i data-color={c} className={color === c ? styles.colorActive : ""} />
                  {t(`colors.${c}`)}
                </button>
              ))}
            </div>
          </fieldset>
        )}
      </section>
    </>
  );
}
