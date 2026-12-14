import { useProductTitle } from "@/features/products/use-product-title";
import Image from "@/components/media/DemoImage";
import { ArrowLeft, ArrowRight, Building2, LockKeyhole } from "lucide-react";
import { useLocale, useTranslations } from "next-intl";
import type { SellerCart } from "../state/seller-cart";
import { formatPrice } from "../utils/format-price";
import styles from "./checkout.module.css";
type Props = {
  group: SellerCart;
  placeOrder: () => void;
  orderError: boolean;
  prepare: () => void;
  prepared: boolean;
  showValidation: boolean;
};
export function CheckoutSummary({
  group,
  prepare,
  prepared,
  showValidation,
  placeOrder,
  orderError,
}: Props) {
  const { sellerName: activeSeller, rows, subtotal, quantity } = group;
  const t = useTranslations("Checkout");
  const productTitle = useProductTitle();
  const detailT = useTranslations("Catalog.detail");
  const locale = useLocale();
  const NextIcon = locale === "ar" ? ArrowLeft : ArrowRight;
  return (
    <aside className={styles.summary}>
      <div className={styles.seller}>
        <Building2 size={28} />
        <strong>{activeSeller}</strong>
        <span>{t("sellerOrder", { name: activeSeller ?? "" })}</span>
      </div>
      <h2>{t("summaryWithCount", { count: quantity })}</h2>
      <div className={styles.items}>
        {rows.map(({ item, product, variant }) => (
          <article className={styles.item} key={item.id}>
            <Image
              src={product.image}
              alt={productTitle(product, variant)}
              width={82}
              height={82}
            />
            <div>
              <strong>{productTitle(product, variant)}</strong>
              <small>
                {product.connectivity} · {variant?.model ?? product.model}
                {item.color ? ` · ${detailT(`colors.${item.color}`)}` : ""}
              </small>
              <small>{t("quantity", { count: item.quantity })}</small>
            </div>
            <b>{formatPrice(item.unitPrice * item.quantity, locale)}</b>
          </article>
        ))}
      </div>
      <div className={styles.summaryLine}>
        <span>{t("subtotal")}</span>
        <strong>{formatPrice(subtotal, locale)}</strong>
      </div>
      <div className={styles.summaryLine}>
        <span>{t("shipping")}</span>
        <small>{t("calculatedAfterValidation")}</small>
      </div>
      <div className={styles.summaryLine}>
        <span>{t("taxes")}</span>
        <small>{t("calculatedAfterValidation")}</small>
      </div>
      <div className={styles.total}>
        <strong>{t("estimatedTotal")}</strong>
        <strong>{formatPrice(subtotal, locale)}</strong>
      </div>
      <button type="button" className={styles.submit} onClick={prepared ? placeOrder : prepare}>
        <LockKeyhole size={18} />
        {prepared
          ? locale === "ar"
            ? "إنشاء طلب تجريبي"
            : "Place demo order"
          : t("preparePreview")}
        <NextIcon size={18} />
      </button>
      {orderError && (
        <p role="alert">
          {locale === "ar"
            ? "اسمح بالتخزين المحلي وحاول مجددًا"
            : "Enable local storage and try again."}
        </p>
      )}
      {showValidation && (
        <p className={styles.validation} role="alert">
          {t("completeRequired")}
        </p>
      )}
      <p className={styles.disclaimer}>
        <LockKeyhole size={15} />
        {t("noSubmissionNotice")}
      </p>
      <p className={styles.disclaimer}>{t("totalsNote")}</p>
    </aside>
  );
}
