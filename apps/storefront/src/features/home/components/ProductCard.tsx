"use client";

import Image from "next/image";
import { useState } from "react";
import { Heart, ShoppingCart } from "lucide-react";
import { useTranslations } from "next-intl";
import { Link } from "@/i18n/navigation";
import { Button } from "@souq-smart/ui";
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
  const [isSaved, setIsSaved] = useState(false);

  return (
    <article className={styles.productCard}>
      <div className={styles.productVisual}>
        <Image
          src={product.image}
          alt={product.title}
          width={360}
          height={260}
          className={styles.productImage}
        />
        <span className={styles.productBadge}>{t("featured")}</span>
        <button
          type="button"
          className={`${styles.wishlistButton} ${isSaved ? styles.wishlistSaved : ""}`}
          onClick={() => setIsSaved((current) => !current)}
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
            disabled
            title={t("cartComingSoon")}
            className={styles.addToCartButton}
          >
            <ShoppingCart size={15} />
            {t("addToCart")}
          </Button>
        </div>
      </div>
    </article>
  );
}
