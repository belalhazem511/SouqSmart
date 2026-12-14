"use client";

import Image from "@/components/media/DemoImage";
import { useEffect, useRef, useState } from "react";
import { Building2, Check, Heart, ShoppingCart, Star } from "lucide-react";
import { useLocale, useTranslations } from "next-intl";
import { Link } from "@/i18n/navigation";
import { Button } from "@souq-smart/ui";
import { getDefaultOffer, type CatalogProduct } from "@/features/products/data/products.data";
import { useCustomerExperience } from "@/features/customer-experience/state/CustomerExperienceProvider";
import { formatPrice } from "../../customer-experience/utils/format-price";
import { productPreviews } from "../data/home.data";
import { DevicePreview } from "../showroom/DevicePreview";
import styles from "../home.module.css";

export function ProductCard({ product }: { product: CatalogProduct }) {
  const itemT = useTranslations("Catalog.items");
  const title = itemT(`${product.messageKey}.title`);
  const defaultOffer = getDefaultOffer(product);
  const t = useTranslations("Common");
  const locale = useLocale();
  const [added, setAdded] = useState(false);
  const confirmationTimer = useRef<ReturnType<typeof setTimeout> | undefined>(undefined);

  useEffect(() => () => clearTimeout(confirmationTimer.current), []);
  const { wishlistSlugs, toggleWishlist, addCartItem } = useCustomerExperience();
  const isSaved = wishlistSlugs.includes(product.slug);
  const reviewCount = new Intl.NumberFormat(locale === "ar" ? "ar-EG" : "en-EG").format(
    product.reviewCount,
  );

  function handleAddToCart() {
    if (!defaultOffer.inStock) return;
    addCartItem({
      productSlug: product.slug,
      sellerOfferId: defaultOffer.id,
      quantity: 1,
      unitPrice: defaultOffer.price,
    });
    clearTimeout(confirmationTimer.current);
    setAdded(true);
    confirmationTimer.current = setTimeout(() => setAdded(false), 1800);
  }

  return (
    <article className={styles.productCard}>
      <div className={styles.productVisual}>
        <Link href={`/products/${product.slug}`} className={styles.productImageLink}>
          <Image
            src={product.image}
            alt={title}
            width={360}
            height={260}
            sizes="(max-width: 640px) 50vw, (max-width: 1260px) 38vw, 20vw"
            className={styles.productImage}
          />
        </Link>

        {productPreviews.some((item) => item.slug === product.slug) && (
          <DevicePreview product={product} title={title} add={handleAddToCart} added={added} />
        )}
        <button
          type="button"
          className={`${styles.wishlistButton} ${isSaved ? styles.wishlistSaved : ""}`}
          onClick={() => toggleWishlist(product.slug)}
          aria-label={isSaved ? t("removeSaved") : t("saveProduct")}
          aria-pressed={isSaved}
        >
          <Heart size={18} fill={isSaved ? "currentColor" : "none"} />
        </button>
      </div>

      <div className={styles.productInfo}>
        <div className={styles.productMeta}>
          <span className={styles.productBrand}>
            <Building2 size={13} aria-hidden="true" />
            {product.brand}
          </span>
          <span className={styles.productRating} aria-label={`${product.rating} (${reviewCount})`}>
            <Star size={13} fill="currentColor" aria-hidden="true" />
            <strong>{product.rating.toFixed(1)}</strong>
            <span>({reviewCount})</span>
          </span>
        </div>
        <h3>
          <Link href={`/products/${product.slug}`} className={styles.productTitleLink}>
            {title}
          </Link>
        </h3>
        <p>{product.connectivity + " · " + product.model}</p>

        <div className={styles.productFooter}>
          <strong>{formatPrice(defaultOffer.price, locale)}</strong>
          <Button
            size="sm"
            variant="primary"
            onClick={handleAddToCart}
            disabled={!defaultOffer?.inStock}
            title={!defaultOffer?.inStock ? t("unavailable") : t("addToCart")}
            className={styles.addToCartButton}
            data-added={added}
          >
            {added ? <Check size={15} /> : <ShoppingCart size={15} />}
            <span>{added ? t("addedToCart") : t("addToCart")}</span>
          </Button>
          <span className={styles.cartAnnouncement} role="status">
            {added ? t("addedToCart") : ""}
          </span>
        </div>
      </div>
    </article>
  );
}
