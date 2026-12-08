"use client";

import { useState, type FormEvent } from "react";
import { ArrowLeft, ArrowRight, CheckCircle2, Star } from "lucide-react";
import { useLocale, useTranslations } from "next-intl";
import { Link } from "@/i18n/navigation";
import type { PreviewOrder } from "../data/customer-experience.data";
import { CustomerPageHeader } from "./CustomerPageHeader";
import styles from "../customer-experience.module.css";

export function OrderReviewPage({ order }: { order: PreviewOrder }) {
  const t = useTranslations("Orders.review");
  const locale = useLocale();
  const [rating, setRating] = useState(5);
  const [review, setReview] = useState("");
  const [previewSaved, setPreviewSaved] = useState(false);
  const BackIcon = locale === "ar" ? ArrowRight : ArrowLeft;

  function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    setPreviewSaved(true);
  }

  return (
    <main className={styles.customerPage}>
      <CustomerPageHeader eyebrow={t("eyebrow", { id: order.id })} title={t("title")} description={t("description")} />
      <Link href={`/orders/${order.id}`} className={styles.backLink}><BackIcon size={16} /> {t("backToOrder")}</Link>
      <form className={styles.formPanel} onSubmit={handleSubmit}>
        <div className={styles.panelHeading}><span className={styles.panelIcon}><Star size={19} /></span><div><h2>{t("ratingTitle")}</h2><p>{t("ratingDescription")}</p></div></div>
        <fieldset className={styles.ratingPicker}><legend>{t("ratingLabel")}</legend><div>{[1, 2, 3, 4, 5].map((value) => <button type="button" key={value} onClick={() => setRating(value)} aria-label={t("chooseRating", { count: value })} aria-pressed={rating === value} className={rating >= value ? styles.ratingStarActive : styles.ratingStar}><Star size={30} fill="currentColor" /></button>)}</div><strong>{t("ratingValue", { count: rating })}</strong></fieldset>
        <label className={styles.formField}><span>{t("reviewLabel")}</span><textarea rows={5} required value={review} onChange={(event) => setReview(event.target.value)} placeholder={t("reviewPlaceholder")} /></label>
        <button type="submit" className={styles.primaryButton}>{t("previewReview")}</button>
        {previewSaved && <div className={styles.inlineSuccess} role="status"><CheckCircle2 size={19} /><div><strong>{t("previewSavedTitle")}</strong><p>{t("previewSavedDescription")}</p></div></div>}
        <p className={styles.formDisclaimer}>{t("verifiedOnly")}</p>
      </form>
    </main>
  );
}
