import {
  ArrowLeft,
  ArrowRight,
  Check,
  CircleHelp,
  Package,
  Truck,
} from "lucide-react";
import { useLocale, useTranslations } from "next-intl";
import { Link } from "@/i18n/navigation";
import type { ShipmentEventKey, ShipmentPreview } from "../data/customer-services.data";
import { CustomerPageHeader } from "@/components/customer/CustomerPageHeader";
import styles from "../customer-services.module.css";

const trackingSteps: ShipmentEventKey[] = [
  "orderConfirmed",
  "preparing",
  "pickedUp",
  "inTransit",
  "outForDelivery",
  "delivered",
];

function formatDate(value: string, locale: string) {
  return new Date(value).toLocaleString(locale === "ar" ? "ar-EG" : "en-EG", {
    dateStyle: "medium",
    timeStyle: "short",
  });
}

function ShipmentCard({
  shipment,
  locale,
}: {
  shipment: ShipmentPreview;
  locale: string;
}) {
  const t = useTranslations("Orders.tracking");
  const latestEvent = shipment.events[shipment.events.length - 1];
  const currentStepIndex = latestEvent
    ? trackingSteps.indexOf(latestEvent.key)
    : -1;

  return (
    <section className={`${styles.panel} ${styles.shipmentCard}`}>
      <header className={styles.shipmentCardHeader}>
        <div className={styles.shipmentSeller}>
          <span className={styles.shipmentSellerIcon}><Package size={20} /></span>
          <span>
            <strong>{shipment.sellerName}</strong>
            <small>{t("sellerShipment")}</small>
          </span>
        </div>
        <span className={`${styles.statusPill} ${
          shipment.status === "delivered"
            ? styles.statusResolved
            : shipment.status === "inTransit"
              ? styles.statusOpen
              : styles.statusReview
        }`}>
          {t(`statuses.${shipment.status}`)}
        </span>
      </header>

      <div className={styles.trackingSummary}>
        <div className={styles.trackingMeta}>
          <small>{t("carrier")}</small>
          <strong>{t(`carriers.${shipment.carrier}`)}</strong>
        </div>
        <div className={styles.trackingMeta}>
          <small>{t("trackingReference")}</small>
          <strong>{shipment.trackingCode}</strong>
        </div>
        <div className={styles.trackingMeta}>
          <small>{t("lastUpdate")}</small>
          <strong>{latestEvent ? formatDate(latestEvent.date, locale) : t("notAvailable")}</strong>
        </div>
      </div>

      <div className={styles.trackingEvents}>
        {trackingSteps.map((key, index) => {
          const event = shipment.events.find((item) => item.key === key);
          const isDone = Boolean(event);
          const isCurrent = isDone && index === currentStepIndex && shipment.status !== "delivered";

          return (
            <div
              className={`${styles.trackingEvent} ${isDone ? styles.trackingEventDone : ""} ${isCurrent ? styles.trackingEventCurrent : ""}`}
              key={key}
            >
              <span className={styles.eventMarker}>
                {isDone ? <Check size={13} /> : index + 1}
              </span>
              <span className={styles.trackingEventCopy}>
                <strong>{t(`events.${key}.title`)}</strong>
                <small>
                  {event
                    ? t(`locations.${event.location}`)
                    : t("pendingStep")}
                </small>
              </span>
              {event && <time dateTime={event.date}>{formatDate(event.date, locale)}</time>}
            </div>
          );
        })}
      </div>
    </section>
  );
}

type TrackingOrder = {
  id: string;
  status: "processing" | "inTransit" | "delivered";
  vendorOrders: { sellerName: string }[];
};

export function ShipmentTrackingPage({
  order,
  shipments,
}: {
  order: TrackingOrder;
  shipments: ShipmentPreview[];
}) {
  const t = useTranslations("Orders.tracking");
  const locale = useLocale();
  const BackIcon = locale === "ar" ? ArrowRight : ArrowLeft;

  return (
    <main className={styles.page}>
      <CustomerPageHeader
        eyebrow={t("eyebrow", { id: order.id })}
        title={t("title")}
        description={t("description")}
      />

      <div className={styles.buttonRow}>
        <Link href={`/orders/${order.id}`} className={styles.textLink}>
          <BackIcon size={16} />
          {t("backToOrder")}
        </Link>
        <Link href="/support" className={styles.textLink}>
          <CircleHelp size={16} />
          {t("contactSupport")}
        </Link>
      </div>

      <div className={styles.previewBanner}>
        <Truck size={18} />
        <span>{t("previewNotice")}</span>
      </div>

      <section className={styles.panel}>
        <div className={styles.panelHeading}>
          <div>
            <h2>{t("parentOrderTitle")}</h2>
            <p>{t("parentOrderDescription", { id: order.id })}</p>
          </div>
          <span className={styles.statusPill}>{t(`statuses.${order.status}`)}</span>
        </div>
        <div className={styles.trackingSummary}>
          <div className={styles.trackingMeta}>
            <small>{t("shipmentCount")}</small>
            <strong>{shipments.length}</strong>
          </div>
          <div className={styles.trackingMeta}>
            <small>{t("sellerCount")}</small>
            <strong>{order.vendorOrders.length}</strong>
          </div>
          <div className={styles.trackingMeta}>
            <small>{t("trackingMode")}</small>
            <strong>{t("illustrativeMode")}</strong>
          </div>
        </div>
      </section>

      {shipments.map((shipment) => (
        <ShipmentCard
          key={shipment.id}
          shipment={shipment}
          locale={locale}
        />
      ))}
    </main>
  );
}
