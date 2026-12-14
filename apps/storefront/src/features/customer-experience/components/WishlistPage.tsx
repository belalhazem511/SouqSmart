"use client";

import Image from "@/components/media/DemoImage";
import { Heart, ShoppingCart, Trash2 } from "lucide-react";
import { useLocale, useTranslations } from "next-intl";
import { Link } from "@/i18n/navigation";
import { getDefaultOffer, productCatalog } from "@/features/products/data/products.data";
import { useCustomerExperience } from "../state/CustomerExperienceProvider";
import { formatPrice } from "../utils/format-price";
import styles from "../customer-experience.module.css";

export function WishlistPage() {
  const t = useTranslations("Account.wishlist");
  const itemT = useTranslations("Catalog.items");
  const commonT = useTranslations("Common");
  const locale = useLocale();
  const { wishlistSlugs, toggleWishlist, addCartItem } = useCustomerExperience();
  const products = wishlistSlugs.flatMap((slug) => {
    const product = productCatalog.find((item) => item.slug === slug);
    return product ? [product] : [];
  });

  return (
    <main className={`${styles.customerPage} ${styles.wishlistPage}`}>
      <div className={styles.wishlistToolbar}>
        <div className={styles.referenceHeading}>
          <h1>
            {t("title")} ({products.length})
          </h1>
          <p>{t("description")}</p>
        </div>
        {products.length > 0 && (
          <button
            type="button"
            className={styles.secondaryButton}
            onClick={() => products.forEach((product) => toggleWishlist(product.slug))}
          >
            <Trash2 size={16} />
            {t("clear")}
          </button>
        )}
      </div>
      {products.length === 0 ? (
        <section className={styles.emptyState}>
          <span className={styles.emptyStateIcon}>
            <Heart size={30} />
          </span>
          <h2>{t("emptyTitle")}</h2>
          <p>{t("emptyDescription")}</p>
          <Link href="/products" className={styles.primaryLink}>
            {t("browseProducts")}
          </Link>
        </section>
      ) : (
        <div className={styles.wishlistGrid}>
          {products.map((product) => {
            const offer = getDefaultOffer(product);
            return (
              <article className={styles.wishlistCard} key={product.slug}>
                <button
                  type="button"
                  className={styles.wishlistHeart}
                  aria-label={t("remove")}
                  onClick={() => toggleWishlist(product.slug)}
                >
                  <Heart size={19} fill="currentColor" />
                </button>
                <Link href={`/products/${product.slug}`} className={styles.wishlistImage}>
                  <Image
                    src={product.image}
                    alt={itemT(`${product.messageKey}.title`)}
                    width={300}
                    height={230}
                  />
                </Link>
                <div className={styles.wishlistCardBody}>
                  <Link href={`/products/${product.slug}`} className={styles.cartItemTitle}>
                    {itemT(`${product.messageKey}.title`)}
                  </Link>
                  <span className={styles.cartItemBrand}>
                    {product.connectivity} · {product.brand}
                  </span>
                  <span className={styles.cartItemBrand}>{offer.sellerName}</span>
                  <strong>{formatPrice(offer.price, locale)}</strong>
                  <span className={offer.inStock ? styles.stockAvailable : styles.stockUnavailable}>
                    {t(offer.inStock ? "inStock" : "unavailable")}
                  </span>
                </div>
                <div className={styles.wishlistActions}>
                  <button
                    type="button"
                    className={styles.primaryButtonSmall}
                    disabled={!offer.inStock}
                    onClick={() =>
                      addCartItem({
                        productSlug: product.slug,
                        sellerOfferId: offer.id,
                        quantity: 1,
                        unitPrice: offer.price,
                      })
                    }
                  >
                    <ShoppingCart size={15} />
                    {commonT("addToCart")}
                  </button>
                  <button
                    type="button"
                    className={styles.secondaryButton}
                    onClick={() => toggleWishlist(product.slug)}
                  >
                    <Trash2 size={16} />
                    {t("remove")}
                  </button>
                </div>
              </article>
            );
          })}
        </div>
      )}
    </main>
  );
}
