"use client";
import { MAX_CART_QUANTITY } from "../state/cart-validation";

import { useProductTitle } from "@/features/products/use-product-title";
import Image from "@/components/media/DemoImage";
import {
  ArrowLeft,
  ArrowRight,
  Building2,
  CheckCircle2,
  Minus,
  Plus,
  ShoppingBag,
  ShoppingCart,
  Trash2,
} from "lucide-react";
import { useLocale, useTranslations } from "next-intl";
import { Link } from "@/i18n/navigation";
import { companyDirectory } from "@/features/companies/data/companies.data";
import { groupCartBySeller } from "../state/seller-cart";
import { useCustomerExperience } from "../state/CustomerExperienceProvider";
import { formatPrice } from "../utils/format-price";
import styles from "./cart.module.css";
import common from "../customer-experience.module.css";

export function CartPage() {
  const t = useTranslations("Cart");
  const productTitle = useProductTitle();
  const detailT = useTranslations("Catalog.detail");
  const locale = useLocale();
  const { cartItems, cartCount, updateCartQuantity, removeCartItem } = useCustomerExperience();
  const NextIcon = locale === "ar" ? ArrowLeft : ArrowRight;
  const { sellerGroups, unavailable } = groupCartBySeller(cartItems);
  return (
    <main className={styles.page}>
      <nav className={styles.breadcrumb} aria-label={t("breadcrumb")}>
        <Link href="/">{t("home")}</Link>
        <NextIcon size={12} />
        <span>{t("cartLabel")}</span>
      </nav>
      <header className={styles.heading}>
        <div>
          <h1>{t("title")}</h1>
          <p>{t("description")}</p>
        </div>
        <strong>
          <ShoppingCart size={24} />
          {t("cartCountLabel", { count: cartCount })}
        </strong>
      </header>
      {unavailable.length > 0 && (
        <section className={common.contentPanel} role="status">
          <p>{t("unavailableItems")}</p>
          {unavailable.map((item) => (
            <button
              key={item.id}
              className={common.secondaryButton}
              type="button"
              onClick={() => removeCartItem(item.id)}
            >
              {t("remove")} · {item.productSlug}
            </button>
          ))}
        </section>
      )}
      {sellerGroups.length === 0 ? (
        <section className={common.emptyState}>
          <span className={common.emptyStateIcon}>
            <ShoppingBag size={30} />
          </span>
          <h2>{t("emptyTitle")}</h2>
          <p>{t("emptyDescription")}</p>
          <Link href="/products" className={common.primaryLink}>
            {t("browseProducts")} <NextIcon size={16} />
          </Link>
        </section>
      ) : (
        sellerGroups.map((group) => {
          const company = companyDirectory.find((candidate) => candidate.name === group.sellerName);
          const { subtotal, available } = group;
          return (
            <section className={styles.seller} key={group.sellerName}>
              <header className={styles.sellerHeader}>
                <div className={styles.sellerIdentity}>
                  <Building2 size={30} className={styles.sellerIcon} />
                  <strong>{group.sellerName}</strong>
                  <span className={styles.divider} />
                  <small>{t("soldBy", { name: group.sellerName })}</small>
                </div>
                <div className={styles.sellerLinks}>
                  {group.rows.every((row) => row.offer.trusted) && (
                    <span>
                      <CheckCircle2 size={18} />
                      {t("trustedSeller")}
                    </span>
                  )}
                  {company && (
                    <Link href={`/companies/${company.slug}`}>
                      {t("viewStore", { name: group.sellerName })}
                      <NextIcon size={15} />
                    </Link>
                  )}
                </div>
              </header>
              <div className={styles.tableHead} aria-hidden="true">
                <span>{t("product")}</span>
                <span>{t("unitPrice")}</span>
                <span>{t("quantity")}</span>
                <span>{t("total")}</span>
                <span />
              </div>
              {group.rows.map(({ item, product, offer, variant }) => (
                <article className={styles.item} key={item.id}>
                  <div className={styles.product}>
                    <Link href={`/products/${product.slug}`} className={styles.image}>
                      <Image
                        src={product.image}
                        alt={productTitle(product, variant)}
                        width={98}
                        height={82}
                      />
                    </Link>
                    <div className={styles.productCopy}>
                      <Link href={`/products/${product.slug}`}>
                        {productTitle(product, variant)}
                      </Link>
                      <small>
                        {product.connectivity} · {variant?.model ?? product.model}
                        {item.color ? ` · ${detailT(`colors.${item.color}`)}` : ""}
                      </small>
                      <small>
                        <Building2 size={13} />
                        {offer.sellerName}
                      </small>
                      {!offer.inStock && <small role="status">{t("unavailableItems")}</small>}
                    </div>
                  </div>
                  <strong className={styles.unitPrice}>
                    {formatPrice(item.unitPrice, locale)}
                  </strong>
                  <div className={styles.quantity}>
                    <button
                      type="button"
                      onClick={() => updateCartQuantity(item.id, item.quantity - 1)}
                      disabled={item.quantity <= 1}
                      aria-label={t("decreaseQuantity")}
                    >
                      <Minus size={15} />
                    </button>
                    <output aria-label={t("quantity")}>{item.quantity}</output>
                    <button
                      type="button"
                      onClick={() => updateCartQuantity(item.id, item.quantity + 1)}
                      disabled={item.quantity >= MAX_CART_QUANTITY}
                      aria-label={t("increaseQuantity")}
                    >
                      <Plus size={15} />
                    </button>
                  </div>
                  <strong className={styles.total}>
                    {formatPrice(item.unitPrice * item.quantity, locale)}
                  </strong>
                  <button
                    className={styles.remove}
                    type="button"
                    onClick={() => removeCartItem(item.id)}
                    aria-label={`${t("remove")} ${productTitle(product, variant)}`}
                  >
                    <Trash2 size={20} />
                  </button>
                </article>
              ))}
              <footer className={styles.sellerFooter}>
                <span>{t("subtotalFor", { name: group.sellerName })}</span>
                <strong>{formatPrice(subtotal, locale)}</strong>
                {available ? (
                  <Link
                    className={styles.checkout}
                    href={`/checkout?seller=${encodeURIComponent(group.sellerName)}`}
                  >
                    <ShoppingCart size={20} />
                    {t("checkoutWith", { name: group.sellerName })}
                    <NextIcon size={17} />
                  </Link>
                ) : (
                  <button type="button" className={styles.checkout} disabled>
                    {t("unavailableItems")}
                  </button>
                )}
              </footer>
            </section>
          );
        })
      )}
    </main>
  );
}
