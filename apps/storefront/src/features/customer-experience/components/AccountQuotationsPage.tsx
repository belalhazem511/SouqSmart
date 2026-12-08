import { ArrowUpRight, FileText, Plus } from "lucide-react";
import { useLocale, useTranslations } from "next-intl";
import { Link } from "@/i18n/navigation";
import { sampleQuotations } from "../data/customer-experience.data";
import { CustomerPageHeader } from "./CustomerPageHeader";
import { CustomerSectionNav } from "./CustomerSectionNav";
import styles from "../customer-experience.module.css";

export function AccountQuotationsPage() {
  const t = useTranslations("Account.quotations");
  const locale = useLocale();

  return (
    <main className={styles.customerPage}>
      <CustomerPageHeader eyebrow={t("eyebrow")} title={t("title")} description={t("description")} />
      <CustomerSectionNav />
      <section className={styles.contentPanel}>
        <div className={styles.panelTitleRow}><div><span className={styles.pageEyebrow}>{t("listLabel")}</span><h2>{t("count", { count: sampleQuotations.length })}</h2></div><Link href="/quotations/new" className={styles.primaryButtonSmall}><Plus size={15} /> {t("newQuotation")}</Link></div>
        <div className={styles.quotationList}>
          {sampleQuotations.map((quotation) => <article className={styles.quotationRow} key={quotation.id}><span className={styles.quotationIcon}><FileText size={19} /></span><div className={styles.quotationRowMain}><strong>{quotation.id}</strong><p>{quotation.property}</p><small>{new Date(`${quotation.createdAt}T00:00:00`).toLocaleDateString(locale === "ar" ? "ar-EG" : "en-EG")} · {t("recipientCount", { count: quotation.recipients.length })}</small></div><span className={`${styles.statusPill} ${styles[`status${quotation.status}`]}`}>{t(`statuses.${quotation.status}`)}</span><span className={styles.quotationOffers}>{t("offers", { count: quotation.offerCount })}</span><Link href="/quotations/new" className={styles.iconLink} aria-label={t("openQuotation")}><ArrowUpRight size={17} /></Link></article>)}
        </div>
        <p className={styles.formDisclaimer}>{t("previewNote")}</p>
      </section>
    </main>
  );
}
