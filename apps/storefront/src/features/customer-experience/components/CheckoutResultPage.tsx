import { ArrowLeft, ArrowRight, CheckCircle2, Clock3, CreditCard, XCircle } from "lucide-react";
import { useLocale, useTranslations } from "next-intl";
import { Link } from "@/i18n/navigation";
import styles from "../customer-experience.module.css";

type CheckoutResultStatus = "success" | "pending" | "failed";

export function CheckoutResultPage({ status }: { status: CheckoutResultStatus }) {
  const t = useTranslations("Checkout.results");
  const locale = useLocale();
  const BackIcon = locale === "ar" ? ArrowRight : ArrowLeft;
  const config = {
    success: { icon: CheckCircle2, className: styles.resultSuccess },
    pending: { icon: Clock3, className: styles.resultPending },
    failed: { icon: XCircle, className: styles.resultFailed },
  }[status];
  const Icon = config.icon;

  return (
    <main className={styles.customerPage}>
      <section className={styles.checkoutResultCard}>
        <span className={`${styles.resultIcon} ${config.className}`}><Icon size={34} /></span>
        <span className={styles.pageEyebrow}>{t("eyebrow")}</span>
        <h1>{t(`${status}.title`)}</h1>
        <p>{t(`${status}.description`)}</p>
        <div className={styles.previewNotice}><CreditCard size={17} /> {t("previewOnly")}</div>
        <div className={styles.resultActions}>
          <Link href="/products" className={styles.primaryButtonLink}>{t("browseProducts")}</Link>
          <Link href="/cart" className={styles.secondaryButtonLink}><BackIcon size={16} /> {t("backToCart")}</Link>
        </div>
      </section>
    </main>
  );
}
