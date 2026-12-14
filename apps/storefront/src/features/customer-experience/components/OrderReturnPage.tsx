"use client";

import { useState, type ChangeEvent, type FormEvent } from "react";
import Image from "@/components/media/DemoImage";
import {
  ArrowLeft,
  ArrowRight,
  CheckCircle2,
  FileImage,
  PackageCheck,
  RotateCcw,
} from "lucide-react";
import { useLocale, useTranslations } from "next-intl";
import { Link } from "@/i18n/navigation";
import { getProductBySlug } from "@/features/products/data/products.data";
import type { PreviewOrder } from "../data/customer-experience.data";
import { formatPrice } from "../utils/format-price";
import { CustomerPageHeader } from "./CustomerPageHeader";
import { useCustomerServices } from "@/features/customer-services/state/CustomerServicesProvider";
import styles from "@/features/customer-services/customer-services.module.css";

const maximumEvidenceFiles = 5;
const maximumEvidenceSize = 5 * 1024 * 1024;

export function OrderReturnPage({ order }: { order: PreviewOrder }) {
  const t = useTranslations("Orders.return");
  const itemT = useTranslations("Catalog.items");
  const locale = useLocale();
  const { createReturnPreview } = useCustomerServices();
  const items = order.vendorOrders.flatMap((vendor) => vendor.items);
  const [selectedItemIndex, setSelectedItemIndex] = useState(0);
  const [quantity, setQuantity] = useState(1);
  const [reason, setReason] = useState("notAsExpected");
  const [details, setDetails] = useState("");
  const [evidenceNames, setEvidenceNames] = useState<string[]>([]);
  const [fileError, setFileError] = useState<string | null>(null);
  const [formError, setFormError] = useState<string | null>(null);
  const [createdRequestId, setCreatedRequestId] = useState<string | null>(null);
  const BackIcon = locale === "ar" ? ArrowRight : ArrowLeft;
  const ForwardIcon = locale === "ar" ? ArrowLeft : ArrowRight;

  const selectedItem = items[selectedItemIndex] ?? items[0];
  const product = selectedItem ? getProductBySlug(selectedItem.productSlug) : undefined;
  const productName = product
    ? itemT(`${product.messageKey}.title`)
    : (selectedItem?.productSlug ?? "");

  function handleEvidenceChange(event: ChangeEvent<HTMLInputElement>) {
    const files = Array.from(event.target.files ?? []);
    setFileError(null);
    setEvidenceNames([]);

    if (files.length > maximumEvidenceFiles) {
      setFileError(t("validation.tooManyFiles"));
      event.target.value = "";
      return;
    }

    const invalidFile = files.find(
      (file) =>
        file.size <= 0 ||
        file.size > maximumEvidenceSize ||
        !["image/png", "image/jpeg", "image/webp"].includes(file.type),
    );

    if (invalidFile) {
      setFileError(t("validation.invalidFile"));
      event.target.value = "";
      return;
    }

    setEvidenceNames(files.map((file) => file.name));
  }

  function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (!selectedItem || fileError || createdRequestId || order.status !== "delivered") return;

    if (details.trim().length < 15) {
      setFormError(t("validation.detailsTooShort"));
      return;
    }

    const requestId = createReturnPreview({
      orderId: order.id,
      productSlug: selectedItem.productSlug,
      quantity: Math.min(selectedItem.quantity, Math.max(1, Math.floor(quantity))),
      reason,
      details: details.trim(),
      evidenceNames,
    });

    setCreatedRequestId(requestId);
  }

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
        <Link href="/account/returns" className={styles.textLink}>
          <RotateCcw size={15} />
          {t("viewReturnHistory")}
        </Link>
      </div>

      <div className={styles.previewBanner}>
        <PackageCheck size={18} />
        <span>{t("noRequestSubmitted")}</span>
      </div>

      {createdRequestId ? (
        <section className={styles.panel}>
          <div className={`${styles.notice} ${styles.noticeSuccess}`} role="status">
            <CheckCircle2 size={19} />
            <span>{t("previewSavedDescription", { id: createdRequestId })}</span>
          </div>
          <div className={styles.buttonRow}>
            <Link href="/account/returns" className={styles.primaryButton}>
              {t("viewReturnHistory")}
            </Link>
            <Link href={`/orders/${order.id}`} className={styles.secondaryButton}>
              {t("backToOrder")}
            </Link>
          </div>
        </section>
      ) : (
        <div className={styles.returnLayout}>
          <form className={`${styles.panel} ${styles.returnFormStack}`} onSubmit={handleSubmit}>
            <div className={styles.panelHeading}>
              <div>
                <h2>{t("formTitle")}</h2>
                <p>{t("formDescription")}</p>
              </div>
              <RotateCcw size={19} />
            </div>

            <label className={styles.field}>
              <span>{t("product")}</span>
              <select
                value={selectedItemIndex}
                onChange={(event) => {
                  setSelectedItemIndex(Number(event.target.value));
                  setQuantity(1);
                }}
              >
                {items.map((item, index) => {
                  const itemProduct = getProductBySlug(item.productSlug);
                  const label = itemProduct
                    ? itemT(`${itemProduct.messageKey}.title`)
                    : item.productSlug;
                  return (
                    <option key={`${item.sellerName}-${item.productSlug}-${index}`} value={index}>
                      {label} · {item.sellerName}
                    </option>
                  );
                })}
              </select>
            </label>

            {selectedItem && (
              <div className={styles.returnProduct}>
                <span className={styles.returnProductImage}>
                  {product && (
                    <Image src={product.image} alt={productName} width={92} height={80} />
                  )}
                </span>
                <span className={styles.returnProductCopy}>
                  <strong>{productName}</strong>
                  <small>{t("sellerLabel", { seller: selectedItem.sellerName })}</small>
                  <small>{t("orderedQuantity", { count: selectedItem.quantity })}</small>
                </span>
                <strong className={styles.returnProductPrice}>
                  {formatPrice(selectedItem.unitPrice, locale)}
                </strong>
              </div>
            )}

            <div className={styles.fieldGrid}>
              <label className={styles.field}>
                <span>{t("quantity")}</span>
                <input
                  type="number"
                  min={1}
                  max={selectedItem?.quantity ?? 1}
                  required
                  value={quantity}
                  onChange={(event) =>
                    setQuantity(
                      Math.min(
                        selectedItem?.quantity ?? 1,
                        Math.max(1, Number(event.target.value) || 1),
                      ),
                    )
                  }
                />
                <small className={styles.fieldHint}>
                  {t("maximumQuantity", { count: selectedItem?.quantity ?? 1 })}
                </small>
              </label>

              <label className={styles.field}>
                <span>{t("reason")}</span>
                <select value={reason} onChange={(event) => setReason(event.target.value)}>
                  {(
                    ["notAsExpected", "damaged", "missingParts", "wrongItem", "other"] as const
                  ).map((key) => (
                    <option key={key} value={key}>
                      {t(`reasons.${key}`)}
                    </option>
                  ))}
                </select>
              </label>

              <label className={`${styles.field} ${styles.fieldWide}`}>
                <span>{t("details")}</span>
                <textarea
                  rows={5}
                  minLength={15}
                  maxLength={500}
                  required
                  value={details}
                  onChange={(event) => setDetails(event.target.value)}
                  placeholder={t("detailsPlaceholder")}
                />
                <small className={styles.fieldHint}>
                  {t("detailsCount", { count: details.length })}
                </small>
              </label>
            </div>

            <label className={styles.filePicker}>
              <span>
                <FileImage size={16} /> {t("evidenceTitle")}
              </span>
              <input
                type="file"
                accept="image/png,image/jpeg,image/webp"
                multiple
                onChange={handleEvidenceChange}
              />
              <small>{t("evidenceHint")}</small>
            </label>

            {evidenceNames.length > 0 && (
              <div className={styles.attachmentNames}>
                {evidenceNames.map((name) => (
                  <span key={name}>
                    <FileImage size={12} />
                    {name}
                  </span>
                ))}
              </div>
            )}

            {formError && (
              <p className={styles.fieldError} role="alert">
                {formError}
              </p>
            )}
            {fileError && (
              <p className={styles.fieldError} role="alert">
                {fileError}
              </p>
            )}

            <button type="submit" className={styles.primaryButton}>
              {t("prepareRequest")}
              <ForwardIcon size={16} />
            </button>
            <p className={styles.fieldHint}>{t("evidenceLocalOnly")}</p>
          </form>

          <aside className={styles.panel}>
            <div className={styles.panelHeading}>
              <div>
                <h2>{t("processTitle")}</h2>
                <p>{t("processDescription")}</p>
              </div>
            </div>
            <div className={styles.returnTimeline}>
              {(["prepare", "review", "arrangement", "inspection", "decision"] as const).map(
                (key, index) => (
                  <div className={styles.returnTimelineStep} key={key}>
                    <span>{index + 1}</span>
                    <div>
                      <strong>{t(`process.${key}.title`)}</strong>
                      <p>{t(`process.${key}.description`)}</p>
                    </div>
                  </div>
                ),
              )}
            </div>
            <div className={`${styles.notice} ${styles.noticeWarning}`}>
              <PackageCheck size={17} />
              <span>{t("policyPending")}</span>
            </div>
          </aside>
        </div>
      )}
    </main>
  );
}
