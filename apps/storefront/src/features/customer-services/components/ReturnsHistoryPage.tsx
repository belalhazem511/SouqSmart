"use client";

import { DemoOrders } from "@souq-smart/ui";
import { ArrowUpRight, PackageCheck, RotateCcw } from "lucide-react";
import { useLocale, useTranslations } from "next-intl";
import { Link } from "@/i18n/navigation";
import { getProductBySlug } from "@/features/products/data/products.data";
import { CustomerPageHeader } from "@/components/customer/CustomerPageHeader";
import { CustomerSectionNav } from "@/components/customer/CustomerSectionNav";
import { useCustomerServices } from "../state/CustomerServicesProvider";
import styles from "../customer-services.module.css";

function formatDate(value: string, locale: string) {
  return new Date(value).toLocaleDateString(locale === "ar" ? "ar-EG" : "en-EG", {
    dateStyle: "medium",
  });
}

export function ReturnsHistoryPage() {
  const t = useTranslations("Account.returns");
  const returnT = useTranslations("Orders.return");
  const itemT = useTranslations("Catalog.items");
  const locale = useLocale();
  const { returnRequests } = useCustomerServices();

  return (
    <main className={styles.page}>
      <CustomerPageHeader
        eyebrow={t("eyebrow")}
        title={t("title")}
        description={t("description")}
      />
      <CustomerSectionNav />

      <DemoOrders locale={locale} role="buyer" section="returns" />
      {returnRequests.length > 0 ? (
        <section className={styles.panel}>
          <div className={styles.panelHeading}>
            <div>
              <h2>{t("listTitle")}</h2>
              <p>{t("count", { count: returnRequests.length })}</p>
            </div>
            <RotateCcw size={20} />
          </div>

          <div className={styles.returnHistoryList}>
            {returnRequests.map((request) => {
              const product = getProductBySlug(request.productSlug);
              const productName = product
                ? itemT(`${product.messageKey}.title`)
                : request.productSlug;

              return (
                <article className={styles.returnHistoryCard} key={request.id}>
                  <div className={styles.returnHistoryIdentity}>
                    <strong>{productName}</strong>
                    <small>
                      {t("requestMeta", {
                        id: request.id,
                        order: request.orderId,
                        date: formatDate(request.createdAt, locale),
                      })}
                    </small>
                    <small>
                      {t("quantity", { count: request.quantity })} ·{" "}
                      {returnT(`reasons.${request.reason}`)}
                    </small>
                  </div>
                  <div className={styles.buttonRow}>
                    <span className={styles.statusPill}>{t("preparedLocally")}</span>
                    <Link href={`/orders/${request.orderId}`} className={styles.textLink}>
                      {t("viewOrder")}
                      <ArrowUpRight size={14} />
                    </Link>
                  </div>
                </article>
              );
            })}
          </div>
        </section>
      ) : (
        <section className={styles.emptyState}>
          <PackageCheck size={30} />
          <strong>{t("empty.title")}</strong>
          <p>{t("empty.description")}</p>
          <Link href="/orders" className={styles.primaryButton}>
            {t("empty.orders")}
            <ArrowUpRight size={15} />
          </Link>
        </section>
      )}

      <div className={styles.previewBanner}>
        <RotateCcw size={17} />
        <span>{t("previewNotice")}</span>
      </div>
    </main>
  );
}
