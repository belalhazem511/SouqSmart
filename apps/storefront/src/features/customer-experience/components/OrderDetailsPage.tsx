import Image from "@/components/media/DemoImage";
import { ArrowLeft, ArrowRight, CheckCircle2, CircleHelp, Package, Truck } from "lucide-react";
import { useLocale, useTranslations } from "next-intl";
import { Link } from "@/i18n/navigation";
import { getProductBySlug } from "@/features/products/data/products.data";
import type { PreviewOrder } from "../data/customer-experience.data";
import { formatPrice } from "../utils/format-price";
import { CustomerPageHeader } from "./CustomerPageHeader";
import styles from "../customer-experience.module.css";

export function OrderDetailsPage({ order }: { order: PreviewOrder }) {
  const t = useTranslations("Orders.details");
  const itemT = useTranslations("Catalog.items");
  const locale = useLocale();
  const BackIcon = locale === "ar" ? ArrowRight : ArrowLeft;

  return (
    <main className={styles.customerPage}>
      <CustomerPageHeader
        eyebrow={t("eyebrow", { id: order.id })}
        title={t("title")}
        description={t("description")}
      />
      <div className={styles.detailActionBar}>
        <Link href="/orders" className={styles.backLink}>
          <BackIcon size={16} /> {t("backToOrders")}
        </Link>
        <span
          className={`${styles.statusPill} ${order.status === "delivered" ? styles.statusDelivered : order.status === "processing" ? styles.statusProcessing : styles.statusInTransit}`}
        >
          {t(`statuses.${order.status}`)}
        </span>
      </div>
      <div className={styles.orderDetailsLayout}>
        <div className={styles.orderDetailsMain}>
          <section className={styles.contentPanel}>
            <div className={styles.panelTitleRow}>
              <div>
                <span className={styles.pageEyebrow}>{t("trackingLabel")}</span>
                <h2>{t("shipmentProgress")}</h2>
              </div>
              <Truck size={20} />
            </div>
            <div className={styles.orderTimeline}>
              {["confirmed", "processing", "shipped", "delivered"].map((status, index) => (
                <div
                  className={`${styles.timelineStep} ${index < (order.status === "delivered" ? 4 : order.status === "inTransit" ? 3 : 2) ? styles.timelineStepDone : ""}`}
                  key={status}
                >
                  <span>
                    {index <
                    (order.status === "delivered" ? 4 : order.status === "inTransit" ? 3 : 2) ? (
                      <CheckCircle2 size={16} />
                    ) : (
                      index + 1
                    )}
                  </span>
                  <strong>{t(`timeline.${status}`)}</strong>
                  <small>{index === 0 ? order.placedAt : t("illustrative")}</small>
                </div>
              ))}
            </div>
            <p className={styles.formDisclaimer}>{t("trackingNote")}</p>
          </section>

          {order.vendorOrders.map((vendor) => (
            <section className={styles.contentPanel} key={vendor.sellerName}>
              <div className={styles.panelTitleRow}>
                <div>
                  <span className={styles.pageEyebrow}>{t("sellerOrder")}</span>
                  <h2>{vendor.sellerName}</h2>
                </div>
                <span
                  className={`${styles.statusPill} ${vendor.status === "delivered" ? styles.statusDelivered : vendor.status === "shipped" ? styles.statusInTransit : styles.statusProcessing}`}
                >
                  {t(`statuses.${vendor.status === "shipped" ? "inTransit" : vendor.status}`)}
                </span>
              </div>
              {vendor.items.map((item) => {
                const product = getProductBySlug(item.productSlug);
                if (!product) return null;
                return (
                  <div className={styles.detailOrderItem} key={item.productSlug}>
                    <Image
                      src={product.image}
                      alt={itemT(`${product.messageKey}.title`)}
                      width={92}
                      height={80}
                    />
                    <div>
                      <strong>{itemT(`${product.messageKey}.title`)}</strong>
                      <small>{t("quantity", { count: item.quantity })}</small>
                    </div>
                    <b>{formatPrice(item.unitPrice * item.quantity, locale)}</b>
                  </div>
                );
              })}
            </section>
          ))}
        </div>
        <aside className={styles.summaryCard}>
          <span className={styles.pageEyebrow}>{t("summaryLabel")}</span>
          <h2>{t("orderSummary")}</h2>
          <div className={styles.summaryRow}>
            <span>{t("orderNumber")}</span>
            <strong>{order.id}</strong>
          </div>
          <div className={styles.summaryRow}>
            <span>{t("sellerCount", { count: order.vendorOrders.length })}</span>
            <strong>{order.vendorOrders.length}</strong>
          </div>
          <div className={styles.summaryTotal}>
            <span>{t("total")}</span>
            <strong>{formatPrice(order.total, locale)}</strong>
          </div>
          <div className={styles.orderActionLinks}>
            <Link href={`/orders/${order.id}/tracking`}>
              <Truck size={16} />
              {t("trackShipment")}
            </Link>
            <Link href={`/orders/${order.id}/installation`}>
              <Truck size={16} />
              {t("installationDetails")}
            </Link>
            <Link href={`/orders/${order.id}/return`}>
              <Package size={16} />
              {t("requestReturn")}
            </Link>
            <Link href={`/orders/${order.id}/review`}>
              <CheckCircle2 size={16} />
              {t("writeReview")}
            </Link>
            <Link href="/support">
              <CircleHelp size={16} />
              {t("contactSupport")}
            </Link>
          </div>
          <p className={styles.summaryFootnote}>{t("previewNote")}</p>
        </aside>
      </div>
    </main>
  );
}
