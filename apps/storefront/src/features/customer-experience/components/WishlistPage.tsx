"use client";

import Image from "@/components/media/DemoImage";
import { Heart, ShoppingCart, Trash2 } from "lucide-react";
import { useLocale, useTranslations } from "next-intl";
import { Link } from "@/i18n/navigation";
import { getDefaultOffer, productCatalog } from "@/features/products/data/products.data";
import { useCustomerExperience } from "../state/CustomerExperienceProvider";
import { formatPrice } from "../utils/format-price";
import { CustomerPageHeader } from "./CustomerPageHeader";
import { CustomerSectionNav } from "./CustomerSectionNav";
import styles from "../customer-experience.module.css";

export function WishlistPage() {
  const t = useTranslations("Account.wishlist");
  const itemT = useTranslations("Catalog.items");
  const commonT = useTranslations("Common");
  const locale = useLocale();
  const { wishlistSlugs, toggleWishlist, addCartItem } = useCustomerExperience();
  const products = productCatalog.filter((product) => wishlistSlugs.includes(product.slug));

  return (
    <main className={styles.customerPage}>
      <CustomerPageHeader eyebrow={t("eyebrow")} title={t("title")} description={t("description")} />
      <CustomerSectionNav />
      {products.length === 0 ? (
        <section className={styles.emptyState}><span className={styles.emptyStateIcon}><Heart size={30} /></span><h2>{t("emptyTitle")}</h2><p>{t("emptyDescription")}</p><Link href="/products" className={styles.primaryLink}>{t("browseProducts")}</Link></section>
      ) : (
        <div className={styles.wishlistGrid}>
          {products.map((product) => {
            const offer = getDefaultOffer(product);
            return (
              <article className={styles.wishlistCard} key={product.slug}>
                <Link href={`/products/${product.slug}`} className={styles.wishlistImage}><Image src={product.image} alt={itemT(`${product.messageKey}.title`)} width={300} height={230} /></Link>
                <div className={styles.wishlistCardBody}><span className={styles.cartItemBrand}>{product.brand} · {offer.sellerName}</span><Link href={`/products/${product.slug}`} className={styles.cartItemTitle}>{itemT(`${product.messageKey}.title`)}</Link><strong>{formatPrice(offer.price, locale)}</strong><div className={styles.wishlistActions}><button type="button" className={styles.primaryButtonSmall} onClick={() => addCartItem({ productSlug: product.slug, sellerOfferId: offer.id, quantity: 1, unitPrice: offer.price })}><ShoppingCart size={15} />{commonT("addToCart")}</button><button type="button" className={styles.iconActionDanger} onClick={() => toggleWishlist(product.slug)} aria-label={t("remove")}><Trash2 size={16} /></button></div></div>
              </article>
            );
          })}
        </div>
      )}
    </main>
  );
}
