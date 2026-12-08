"use client";

import Image from "@/components/media/DemoImage";
import { useEffect, useRef, useState } from "react";
import { Check, Heart, ShoppingCart } from "lucide-react";
import { useTranslations } from "next-intl";
import { Link } from "@/i18n/navigation";
import { Button } from "@souq-smart/ui";
import { getDefaultOffer, getProductBySlug } from "@/features/products/data/products.data";
import { useCustomerExperience } from "@/features/customer-experience/state/CustomerExperienceProvider";
import type { ProductPreview } from "../data/home.data";
import styles from "../home.module.css";

type ProductCardProps = {
  product: ProductPreview & {
    title: string;
    description: string;
    priceLabel: string;
  };
};

export function ProductCard({ product }: ProductCardProps) {
  const t = useTranslations("Common");
  const [added, setAdded] = useState(false);
  const confirmationTimer = useRef<ReturnType<typeof setTimeout> | undefined>(undefined);

  useEffect(() => () => clearTimeout(confirmationTimer.current), []);
  const { wishlistSlugs, toggleWishlist, addCartItem } = useCustomerExperience();
  const isSaved = wishlistSlugs.includes(product.slug);
  const catalogProduct = getProductBySlug(product.slug);
  const defaultOffer = catalogProduct ? getDefaultOffer(catalogProduct) : undefined;

  function handleAddToCart() {
    if (!catalogProduct || !defaultOffer || !defaultOffer.inStock) return;
    addCartItem({ productSlug: catalogProduct.slug, sellerOfferId: defaultOffer.id, quantity: 1, unitPrice: defaultOffer.price });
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
            alt={product.title}
            width={360}
            height={260}
            sizes="(max-width: 640px) 50vw, (max-width: 1260px) 38vw, 20vw"
            className={styles.productImage}
          />
        </Link>
        <span className={styles.productBadge}>{t("featured")}</span>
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
        <span className={styles.productBrand}>{product.brand}</span>
        <h3>
          <Link href={`/products/${product.slug}`} className={styles.productTitleLink}>
            {product.title}
          </Link>
        </h3>
        <p>{product.description}</p>

        <div className={styles.productFooter}>
          <strong>{product.priceLabel}</strong>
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
            <span>{t("addToCart")}</span>
          </Button>
          <span className={styles.cartAnnouncement} role="status">{added ? t("addedToCart") : ""}</span>
        </div>
      </div>
    </article>
  );
}
