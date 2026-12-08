"use client";

import { useState, type FormEvent } from "react";
import { ArrowLeft, ArrowRight, CheckCircle2, PackageCheck } from "lucide-react";
import { useLocale, useTranslations } from "next-intl";
import { Link } from "@/i18n/navigation";
import type { PreviewOrder } from "../data/customer-experience.data";
import { CustomerPageHeader } from "./CustomerPageHeader";
import styles from "../customer-experience.module.css";

export function OrderReturnPage({ order }: { order: PreviewOrder }) {
  const t = useTranslations("Orders.return");
  const locale = useLocale();
  const [productSlug, setProductSlug] = useState(order.vendorOrders[0]?.items[0]?.productSlug ?? "");
  const [reason, setReason] = useState("notAsExpected");
  const [details, setDetails] = useState("");
  const [previewSaved, setPreviewSaved] = useState(false);
  const BackIcon = locale === "ar" ? ArrowRight : ArrowLeft;

  function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    setPreviewSaved(true);
  }

  const items = order.vendorOrders.flatMap((vendor) => vendor.items);

  return (
    <main className={styles.customerPage}>
      <CustomerPageHeader eyebrow={t("eyebrow", { id: order.id })} title={t("title")} description={t("description")} />
      <Link href={`/orders/${order.id}`} className={styles.backLink}><BackIcon size={16} /> {t("backToOrder")}</Link>
      <div className={styles.formAndAsideLayout}>
        <form className={styles.formPanel} onSubmit={handleSubmit}>
          <div className={styles.panelHeading}><span className={styles.panelIcon}><PackageCheck size={19} /></span><div><h2>{t("formTitle")}</h2><p>{t("formDescription")}</p></div></div>
          <label className={styles.formField}><span>{t("product")}</span><select value={productSlug} onChange={(event) => setProductSlug(event.target.value)}>{items.map((item) => <option key={item.productSlug} value={item.productSlug}>{item.productSlug}</option>)}</select></label>
          <label className={styles.formField}><span>{t("reason")}</span><select value={reason} onChange={(event) => setReason(event.target.value)}>{(["notAsExpected", "damaged", "missingParts", "wrongItem", "other"] as const).map((key) => <option key={key} value={key}>{t(`reasons.${key}`)}</option>)}</select></label>
          <label className={styles.formField}><span>{t("details")}</span><textarea rows={5} required value={details} onChange={(event) => setDetails(event.target.value)} placeholder={t("detailsPlaceholder")} /></label>
          <button type="submit" className={styles.primaryButton}>{t("prepareRequest")}</button>
          {previewSaved && <div className={styles.inlineSuccess} role="status"><CheckCircle2 size={19} /><div><strong>{t("previewSavedTitle")}</strong><p>{t("previewSavedDescription")}</p></div></div>}
          <p className={styles.formDisclaimer}>{t("noRequestSubmitted")}</p>
        </form>
        <aside className={styles.summaryCard}><h2>{t("returnGuidanceTitle")}</h2><p>{t("returnGuidanceDescription")}</p><ul className={styles.guidanceList}><li>{t("guidanceOne")}</li><li>{t("guidanceTwo")}</li><li>{t("guidanceThree")}</li></ul><div className={styles.previewNotice}>{t("policyPending")}</div></aside>
      </div>
    </main>
  );
}
