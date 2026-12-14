"use client";

import { useState, type FormEvent } from "react";
import { ArrowLeft, ArrowRight, Building2, CheckCircle2, Star } from "lucide-react";
import { useLocale, useTranslations } from "next-intl";
import { Link } from "@/i18n/navigation";
import Image from "@/components/media/DemoImage";
import { getProductBySlug } from "@/features/products/data/products.data";
import type { PreviewOrder } from "../data/customer-experience.data";
import { CustomerPageHeader } from "./CustomerPageHeader";
import styles from "../customer-experience.module.css";

export function OrderReviewPage({ order }: { order: PreviewOrder }) {
  const t = useTranslations("Orders.review");
  const locale = useLocale();
  const [rating, setRating] = useState(5);
  const [review, setReview] = useState("");
  const [companyRating, setCompanyRating] = useState(5);
  const [companyReview, setCompanyReview] = useState("");
  const itemT = useTranslations("Catalog.items");
  const firstVendor = order.vendorOrders[0];
  const firstItem = firstVendor?.items[0];
  const product = firstItem ? getProductBySlug(firstItem.productSlug) : undefined;
  const [previewSaved, setPreviewSaved] = useState(false);
  const BackIcon = locale === "ar" ? ArrowRight : ArrowLeft;

  function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    setPreviewSaved(true);
  }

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
      <div className={styles.contentPanel}>
        <div className={styles.panelTitleRow}>
          <strong>{order.id}</strong>
          <span className={styles.statusPill}>{t("orderLabel")}</span>
        </div>
      </div>
      <form className={styles.reviewLayout} onSubmit={handleSubmit}>
        <section className={styles.formPanel}>
          <div className={styles.panelHeading}>
            <span className={styles.panelIcon}>
              <Star size={19} />
            </span>
            <div>
              <h2>{t("productRatingTitle")}</h2>
              <p>{t("ratingDescription")}</p>
            </div>
          </div>
          {product && (
            <div className={styles.reviewProduct}>
              <Image
                src={product.image}
                alt={itemT(`${product.messageKey}.title`)}
                width={88}
                height={72}
              />
              <div>
                <strong>{itemT(`${product.messageKey}.title`)}</strong>
                <p>{firstVendor?.sellerName}</p>
              </div>
            </div>
          )}
          <fieldset className={styles.ratingPicker}>
            <legend>{t("ratingLabel")}</legend>
            <div>
              {[1, 2, 3, 4, 5].map((value) => (
                <button
                  type="button"
                  key={value}
                  onClick={() => setRating(value)}
                  aria-label={t("chooseRating", { count: value })}
                  aria-pressed={rating === value}
                  className={rating >= value ? styles.ratingStarActive : styles.ratingStar}
                >
                  <Star size={30} fill="currentColor" />
                </button>
              ))}
            </div>
            <strong>{t("ratingValue", { count: rating })}</strong>
          </fieldset>
          <label className={styles.formField}>
            <span>{t("reviewLabel")}</span>
            <textarea
              rows={5}
              required
              value={review}
              onChange={(event) => setReview(event.target.value)}
              placeholder={t("reviewPlaceholder")}
            />
          </label>
        </section>
        <section className={styles.formPanel}>
          <div className={styles.panelHeading}>
            <span className={styles.panelIcon}>
              <Building2 size={19} />
            </span>
            <div>
              <h2>{t("companyRatingTitle")}</h2>
              <p>{firstVendor?.sellerName}</p>
            </div>
          </div>
          <fieldset className={styles.ratingPicker}>
            <legend>{t("ratingLabel")}</legend>
            <div>
              {[1, 2, 3, 4, 5].map((value) => (
                <button
                  type="button"
                  key={value}
                  onClick={() => setCompanyRating(value)}
                  aria-label={t("chooseRating", { count: value })}
                  aria-pressed={companyRating === value}
                  className={companyRating >= value ? styles.ratingStarActive : styles.ratingStar}
                >
                  <Star size={30} fill="currentColor" />
                </button>
              ))}
            </div>
            <strong>{t("ratingValue", { count: companyRating })}</strong>
          </fieldset>
          <label className={styles.formField}>
            <span>{t("companyReviewLabel")}</span>
            <textarea
              rows={5}
              value={companyReview}
              onChange={(event) => setCompanyReview(event.target.value)}
              placeholder={t("reviewPlaceholder")}
            />
          </label>
        </section>
        <div className={styles.reviewSubmit}>
          <button type="submit" className={styles.primaryButton}>
            {t("previewReview")}
          </button>
          {previewSaved && (
            <div className={styles.inlineSuccess} role="status">
              <CheckCircle2 size={19} />
              <div>
                <strong>{t("previewSavedTitle")}</strong>
                <p>{t("previewSavedDescription")}</p>
              </div>
            </div>
          )}
          <p className={styles.formDisclaimer}>{t("verifiedOnly")}</p>
        </div>
      </form>
    </main>
  );
}
