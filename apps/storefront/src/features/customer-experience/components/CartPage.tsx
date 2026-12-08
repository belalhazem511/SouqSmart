"use client";

import Image from "@/components/media/DemoImage";
import { ArrowLeft, ArrowRight, Minus, Plus, ShoppingBag, Trash2, Truck } from "lucide-react";
import { useLocale, useTranslations } from "next-intl";
import { Link } from "@/i18n/navigation";
import { getProductBySlug } from "@/features/products/data/products.data";
import { useCustomerExperience } from "../state/CustomerExperienceProvider";
import { formatPrice } from "../utils/format-price";
import { CustomerPageHeader } from "./CustomerPageHeader";
import styles from "../customer-experience.module.css";

export function CartPage() {
  const t = useTranslations("Cart");
  const itemT = useTranslations("Catalog.items");
  const detailT = useTranslations("Catalog.detail");
  const locale = useLocale();
  const { cartItems, cartSubtotal, updateCartQuantity, removeCartItem } = useCustomerExperience();
  const BackIcon = locale === "ar" ? ArrowRight : ArrowLeft;

  const rows = cartItems.flatMap((item) => {
    const product = getProductBySlug(item.productSlug);
    if (!product) return [];
    const offer = product.offers.find((candidate) => candidate.id === item.sellerOfferId) ?? product.offers[0];
    if (!offer) return [];
    return [{ item, product, offer }];
  });

  const sellerGroups = [...new Set(rows.map((row) => row.offer.sellerName))].map((sellerName) => ({
    sellerName,
    rows: rows.filter((row) => row.offer.sellerName === sellerName),
  }));

  return (
    <main className={styles.customerPage}>
      <CustomerPageHeader eyebrow={t("eyebrow")} title={t("title")} description={t("description")} />

      {rows.length === 0 ? (
        <section className={styles.emptyState}>
          <span className={styles.emptyStateIcon}><ShoppingBag size={30} /></span>
          <h2>{t("emptyTitle")}</h2>
          <p>{t("emptyDescription")}</p>
          <Link href="/products" className={styles.primaryLink}>{t("browseProducts")} <BackIcon size={16} /></Link>
        </section>
      ) : (
        <div className={styles.cartLayout}>
          <div className={styles.cartSellerGroups}>
            <div className={styles.previewNotice}>{t("guestCartNote")}</div>
            {sellerGroups.map((group) => (
              <section className={styles.cartSellerGroup} key={group.sellerName}>
                <header className={styles.cartSellerHeader}>
                  <div className={styles.sellerIdentity}>
                    <span className={styles.sellerAvatar}>{group.sellerName.slice(0, 1)}</span>
                    <div><strong>{group.sellerName}</strong><small>{t("sellerBasket")}</small></div>
                  </div>
                  <span>{t("itemCount", { count: group.rows.reduce((sum, row) => sum + row.item.quantity, 0) })}</span>
                </header>
                {group.rows.map(({ item, product, offer }) => (
                  <article className={styles.cartItem} key={item.id}>
                    <Link href={`/products/${product.slug}`} className={styles.cartItemImage}>
                      <Image src={product.image} alt={itemT(`${product.messageKey}.title`)} width={116} height={100} />
                    </Link>
                    <div className={styles.cartItemInfo}>
                      <span className={styles.cartItemBrand}>{product.brand} · {offer.sellerName}</span>
                      <Link href={`/products/${product.slug}`} className={styles.cartItemTitle}>{itemT(`${product.messageKey}.title`)}</Link>
                      <div className={styles.cartItemOptions}>
                        {item.variantId && <span>{t("variant", { value: detailT(`variantNames.${product.variants?.find((variant) => variant.id === item.variantId)?.labelKey ?? "threeGang"}`) })}</span>}
                        {item.color && <span>{detailT(`colors.${item.color}`)}</span>}
                      </div>
                      <div className={styles.cartItemControls}>
                        <div className={styles.quantityControl}>
                          <button type="button" onClick={() => updateCartQuantity(item.id, item.quantity - 1)} disabled={item.quantity <= 1} aria-label={t("decreaseQuantity")}><Minus size={14} /></button>
                          <output>{item.quantity}</output>
                          <button type="button" onClick={() => updateCartQuantity(item.id, item.quantity + 1)} disabled={item.quantity >= 10} aria-label={t("increaseQuantity")}><Plus size={14} /></button>
                        </div>
                        <button type="button" className={styles.textActionDanger} onClick={() => removeCartItem(item.id)}><Trash2 size={14} /> {t("remove")}</button>
                      </div>
                    </div>
                    <strong className={styles.cartItemPrice}>{formatPrice(item.unitPrice * item.quantity, locale)}</strong>
                  </article>
                ))}
                <footer className={styles.cartSellerFooter}>
                  <span>{t("sellerSubtotal")}</span>
                  <strong>{formatPrice(group.rows.reduce((sum, row) => sum + row.item.unitPrice * row.item.quantity, 0), locale)}</strong>
                </footer>
              </section>
            ))}
            <Link href="/products" className={styles.backLink}><BackIcon size={16} /> {t("continueShopping")}</Link>
          </div>

          <aside className={styles.summaryCard}>
            <h2>{t("summaryTitle")}</h2>
            <div className={styles.summaryRow}><span>{t("itemsSubtotal")}</span><strong>{formatPrice(cartSubtotal, locale)}</strong></div>
            <div className={styles.summaryRow}><span>{t("shipping")}</span><span>{t("calculatedLater")}</span></div>
            <div className={styles.summaryRow}><span>{t("taxes")}</span><span>{t("calculatedLater")}</span></div>
            <div className={styles.summaryTotal}><span>{t("estimatedTotal")}</span><strong>{formatPrice(cartSubtotal, locale)}</strong></div>
            <p className={styles.summaryFootnote}>{t("totalsNote")}</p>
            <Link href="/checkout" className={styles.primaryButtonLink}>{t("continueToCheckout")}</Link>
            <div className={styles.summaryTrust}><Truck size={17} /><span>{t("shippingFlexibility")}</span></div>
          </aside>
        </div>
      )}
    </main>
  );
}
