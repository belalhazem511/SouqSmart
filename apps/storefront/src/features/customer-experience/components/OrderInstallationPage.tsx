import { ArrowLeft, ArrowRight, CalendarClock, CheckCircle2, MapPin, Wrench } from "lucide-react";
import { useLocale, useTranslations } from "next-intl";
import { Link } from "@/i18n/navigation";
import type { PreviewOrder } from "../data/customer-experience.data";
import { CustomerPageHeader } from "./CustomerPageHeader";
import styles from "../customer-experience.module.css";

export function OrderInstallationPage({ order }: { order: PreviewOrder }) {
  const t = useTranslations("Orders.installation");
  const locale = useLocale();
  const BackIcon = locale === "ar" ? ArrowRight : ArrowLeft;

  return (
    <main className={styles.customerPage}>
      <CustomerPageHeader
        eyebrow={t("eyebrow", { id: order.id })}
        title={t("title")}
        description={t("description")}
      />
      <Link href={`/orders/${order.id}`} className={styles.backLink}>
        <BackIcon size={16} /> {t("backToOrder")}
      </Link>
      <section className={styles.contentPanel}>
        <div className={styles.panelTitleRow}>
          <div>
            <span className={styles.pageEyebrow}>{t("serviceLabel")}</span>
            <h2>{t("serviceTitle")}</h2>
          </div>
          <span className={styles.statusPill}>{t("previewStatus")}</span>
        </div>
        <div className={styles.installationInfoGrid}>
          <div>
            <MapPin size={19} />
            <span>
              <small>{t("location")}</small>
              <strong>{t("locationPending")}</strong>
            </span>
          </div>
          <div>
            <CalendarClock size={19} />
            <span>
              <small>{t("schedule")}</small>
              <strong>{t("schedulePending")}</strong>
            </span>
          </div>
          <div>
            <Wrench size={19} />
            <span>
              <small>{t("provider")}</small>
              <strong>{t("providerPending")}</strong>
            </span>
          </div>
        </div>
        <div className={styles.installationTimeline}>
          {["request", "review", "schedule", "visit", "completed"].map((key, index) => (
            <div className={styles.installationTimelineStep} key={key}>
              <span>{index === 0 ? <CheckCircle2 size={16} /> : index + 1}</span>
              <div>
                <strong>{t(`steps.${key}.title`)}</strong>
                <p>{t(`steps.${key}.description`)}</p>
              </div>
            </div>
          ))}
        </div>
        <p className={styles.formDisclaimer}>{t("previewNote")}</p>
      </section>
    </main>
  );
}
