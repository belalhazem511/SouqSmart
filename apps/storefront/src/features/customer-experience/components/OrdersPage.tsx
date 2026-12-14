"use client";

import { DemoOrders } from "@souq-smart/ui";
import Image from "@/components/media/DemoImage";
import { ArrowUpRight, Package, Search } from "lucide-react";
import { useMemo, useState } from "react";
import { useLocale, useTranslations } from "next-intl";
import { Link } from "@/i18n/navigation";
import { getProductBySlug } from "@/features/products/data/products.data";
import { sampleOrders, type PreviewOrderStatus } from "../data/customer-experience.data";
import { formatPrice } from "../utils/format-price";
import { CustomerPageHeader } from "./CustomerPageHeader";
import styles from "../customer-experience.module.css";

type OrderFilter = "all" | PreviewOrderStatus;

export function OrdersPage() {
  const t = useTranslations("Orders");
  const itemT = useTranslations("Catalog.items");
  const locale = useLocale();
  const [filter, setFilter] = useState<OrderFilter>("all");
  const [search, setSearch] = useState("");
  const filteredOrders = useMemo(
    () =>
      sampleOrders.filter((order) => {
        const matchesFilter = filter === "all" || order.status === filter;
        const matchesSearch =
          `${order.id} ${order.vendorOrders.map((vendor) => vendor.sellerName).join(" ")}`
            .toLowerCase()
            .includes(search.toLowerCase());
        return matchesFilter && matchesSearch;
      }),
    [filter, search],
  );

  return (
    <main className={styles.customerPage}>
      <CustomerPageHeader
        eyebrow={t("eyebrow")}
        title={t("title")}
        description={t("description")}
      />
      <DemoOrders locale={locale} role="buyer" section="orders" />
      <div className={styles.orderToolbar}>
        <div className={styles.orderFilters}>
          {(["all", "processing", "inTransit", "delivered"] as const).map((status) => (
            <button
              type="button"
              key={status}
              className={filter === status ? styles.filterChipActive : styles.filterChip}
              onClick={() => setFilter(status)}
            >
              {t(`filters.${status}`)}
            </button>
          ))}
        </div>
        <label className={styles.orderSearch}>
          <Search size={17} />
          <input
            value={search}
            onChange={(event) => setSearch(event.target.value)}
            placeholder={t("searchPlaceholder")}
          />
        </label>
      </div>
      <div className={styles.orderList}>
        {filteredOrders.length === 0 ? (
          <section className={styles.emptyState}>
            <Package size={30} />
            <h2>{t("emptyTitle")}</h2>
            <p>{t("emptyDescription")}</p>
          </section>
        ) : (
          filteredOrders.map((order) => {
            const allItems = order.vendorOrders.flatMap((vendor) => vendor.items);
            return (
              <article className={styles.orderCard} key={order.id}>
                <header className={styles.orderCardHeader}>
                  <div>
                    <span className={styles.pageEyebrow}>{t("orderNumber")}</span>
                    <strong>{order.id}</strong>
                  </div>
                  <span
                    className={`${styles.statusPill} ${order.status === "delivered" ? styles.statusDelivered : order.status === "inTransit" ? styles.statusInTransit : styles.statusProcessing}`}
                  >
                    {t(`statuses.${order.status}`)}
                  </span>
                </header>
                <div className={styles.orderCardMeta}>
                  <span>
                    {t("placedOn", {
                      date: new Date(`${order.placedAt}T00:00:00`).toLocaleDateString(
                        locale === "ar" ? "ar-EG" : "en-EG",
                      ),
                    })}
                  </span>
                  <span>{t("sellerCount", { count: order.vendorOrders.length })}</span>
                  <strong>{formatPrice(order.total, locale)}</strong>
                </div>
                <div className={styles.orderCardProducts}>
                  {allItems.slice(0, 4).map((item) => {
                    const product = getProductBySlug(item.productSlug);
                    if (!product) return null;
                    return (
                      <span
                        className={styles.orderProductThumb}
                        key={`${order.id}-${item.productSlug}`}
                        title={itemT(`${product.messageKey}.title`)}
                      >
                        <Image
                          src={product.image}
                          alt={itemT(`${product.messageKey}.title`)}
                          width={64}
                          height={56}
                        />
                      </span>
                    );
                  })}
                  <span className={styles.orderProductCount}>
                    {t("itemCount", { count: allItems.length })}
                  </span>
                </div>
                <footer className={styles.orderCardFooter}>
                  <span>{t("parentOrderNote")}</span>
                  <Link href={`/orders/${order.id}`} className={styles.inlineLink}>
                    {t("viewDetails")} <ArrowUpRight size={15} />
                  </Link>
                </footer>
              </article>
            );
          })
        )}
      </div>
      <p className={styles.formDisclaimer}>{t("previewNote")}</p>
    </main>
  );
}
