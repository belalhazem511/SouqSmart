"use client";

import { formatPrice } from "../../../customer-experience/utils/format-price";
import Image from "@/components/media/DemoImage";
import { useEffect, useRef, useState } from "react";
import { ArrowUpRight, Network, Tag, Check, Heart, Scale, ShoppingCart, Star } from "lucide-react";
import { useLocale, useTranslations } from "next-intl";
import { useCustomerExperience } from "@/features/customer-experience/state/CustomerExperienceProvider";
import { Link } from "@/i18n/navigation";
import { isProductInStock, type CatalogProduct } from "../../data/products.data";
import styles from "../../products.module.css";
import referenceStyles from "../../catalog-reference.module.css";

import { getPreferredOffer } from "./preferredOffer";
export function CatalogProductCard({
  product,
  selected,
  compareDisabled,
  onToggleCompare,
  preferredSeller,
  compact = false,
  referenceCatalog = false,
}: {
  product: CatalogProduct;
  selected: boolean;
  compareDisabled: boolean;
  onToggleCompare: (slug: string) => void;
  preferredSeller?: string;
  compact?: boolean;
  referenceCatalog?: boolean;
}) {
  const t = useTranslations("Catalog.card");
  const itemT = useTranslations("Catalog.items");
  const locale = useLocale();
  const { wishlistSlugs, toggleWishlist, addCartItem } = useCustomerExperience();
  const [addedToCart, setAddedToCart] = useState(false);
  const confirmationTimer = useRef<ReturnType<typeof setTimeout> | undefined>(undefined);

  useEffect(() => () => clearTimeout(confirmationTimer.current), []);
  const isSaved = wishlistSlugs.includes(product.slug);
  const offer = getPreferredOffer(product, preferredSeller);
  const inStock = preferredSeller ? offer.inStock : isProductInStock(product);

  function handleQuickAdd() {
    if (!offer.inStock) return;
    addCartItem({
      productSlug: product.slug,
      sellerOfferId: offer.id,
      quantity: 1,
      unitPrice: offer.price,
    });
    clearTimeout(confirmationTimer.current);
    setAddedToCart(true);
    confirmationTimer.current = setTimeout(() => setAddedToCart(false), 1800);
  }

  if (referenceCatalog) {
    return (
      <article className={referenceStyles.card}>
        <div className={referenceStyles.visual}>
          <Link href={`/products/${product.slug}`} className={referenceStyles.imageLink}>
            <Image
              src={product.image}
              alt={itemT(`${product.messageKey}.title`)}
              width={520}
              height={380}
              sizes="(max-width: 700px) 50vw, 22vw"
              className={referenceStyles.productImage}
            />
          </Link>
          {product.hubRequired && (
            <span className={referenceStyles.hubBadge}>
              <Network size={15} />
              {t("needsHub")}
            </span>
          )}
          <button
            type="button"
            className={referenceStyles.heart}
            onClick={() => toggleWishlist(product.slug)}
            aria-label={isSaved ? t("removeFromWishlist") : t("saveProduct")}
            aria-pressed={isSaved}
          >
            <Heart size={20} fill={isSaved ? "currentColor" : "none"} />
          </button>
        </div>
        <div className={referenceStyles.cardBody}>
          <Link href={`/products/${product.slug}`} className={referenceStyles.productTitle}>
            {itemT(`${product.messageKey}.title`)}
          </Link>
          <div className={referenceStyles.meta}>
            <span className={referenceStyles.seller}>
              <Tag size={14} />
              {product.brand} · {offer.sellerName}
            </span>
            <span className={referenceStyles.rating}>
              <Star size={14} fill="currentColor" />
              <strong>{product.rating.toFixed(1)}</strong>
              <span>({product.reviewCount})</span>
            </span>
          </div>
          <button
            className={referenceStyles.compare}
            type="button"
            onClick={() => onToggleCompare(product.slug)}
            disabled={compareDisabled && !selected}
            aria-pressed={selected}
          >
            {selected ? <Check size={15} /> : <Scale size={15} />}
            {selected ? t("selected") : t("compare")}
          </button>
          <div className={referenceStyles.cardBottom}>
            <strong>{formatPrice(offer.price, locale)}</strong>
            <button
              type="button"
              className={referenceStyles.cart}
              onClick={handleQuickAdd}
              disabled={!offer.inStock}
              data-added={addedToCart}
            >
              {addedToCart ? <Check size={17} /> : <ShoppingCart size={17} />}
              <span>{addedToCart ? t("addedToCart") : t("referenceAddToCart")}</span>
            </button>
            <span className={referenceStyles.srOnly} role="status">
              {addedToCart ? t("addedToCart") : ""}
            </span>
          </div>
        </div>
      </article>
    );
  }
  return (
    <article className={`${styles.catalogCard} ${compact ? styles.compactCatalogCard : ""}`}>
      <div className={styles.catalogCardVisual}>
        <Link href={`/products/${product.slug}`} className={styles.catalogImageLink}>
          <Image
            src={product.image}
            alt={itemT(`${product.messageKey}.title`)}
            width={520}
            height={380}
            sizes="(max-width: 640px) 50vw, (max-width: 1100px) 40vw, 25vw"
            className={styles.catalogProductImage}
          />
        </Link>

        {compact
          ? product.hubRequired && <span className={styles.catalogBadge}>{t("needsHub")}</span>
          : product.badge && (
              <span className={styles.catalogBadge}>{t(`badges.${product.badge}`)}</span>
            )}

        <button
          type="button"
          className={`${styles.catalogIconButton} ${styles.saveProductButton} ${isSaved ? styles.savedProductButton : ""}`}
          onClick={() => toggleWishlist(product.slug)}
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

      {compact ? (
        <div className={styles.catalogCardBody}>
          <Link href={`/products/${product.slug}`} className={styles.catalogProductTitle}>
            {itemT(`${product.messageKey}.title`)}
          </Link>
          <div className={styles.compactCatalogMeta}>
            <span className={styles.compactSeller}>
              {product.brand} · {offer.sellerName}
            </span>
            <span className={styles.catalogRating}>
              <Star size={14} fill="currentColor" />
              {product.rating.toFixed(1)}{" "}
              <span>{t("reviewCount", { count: product.reviewCount })}</span>
            </span>
          </div>
          <div className={styles.compactCatalogBottom}>
            <strong>{formatPrice(offer.price, locale)}</strong>
            <button
              type="button"
              className={styles.catalogQuickAdd}
              onClick={handleQuickAdd}
              disabled={!offer.inStock}
              data-added={addedToCart}
            >
              {addedToCart ? <Check size={15} /> : <ShoppingCart size={15} />}
              <span>{t("addToCart")}</span>
            </button>
            <span className={styles.cartAnnouncement} role="status">
              {addedToCart ? t("addedToCart") : ""}
            </span>
          </div>
        </div>
      ) : (
        <div className={styles.catalogCardBody}>
          <div className={styles.catalogCardBrandRow}>
            <span className={styles.catalogBrand}>{product.brand}</span>
            <span
              className={`${styles.stockLabel} ${inStock ? styles.stockAvailable : styles.stockUnavailable}`}
            >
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

          <div className={styles.catalogCardActions}>
            <Link href={`/products/${product.slug}`} className={styles.viewProductLink}>
              {t("viewDetails")}
              <ArrowUpRight size={15} />
            </Link>
            <button
              type="button"
              className={styles.catalogQuickAdd}
              onClick={handleQuickAdd}
              disabled={!offer.inStock}
              data-added={addedToCart}
            >
              {addedToCart ? <Check size={15} /> : <ShoppingCart size={15} />}
              <span>{t("addToCart")}</span>
            </button>
            <span className={styles.cartAnnouncement} role="status">
              {addedToCart ? t("addedToCart") : ""}
            </span>
          </div>
        </div>
      )}
    </article>
  );
}
