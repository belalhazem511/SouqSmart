"use client";

import { Sparkles } from "lucide-react";
import { formatPrice } from "../../utils/format-price";
import styles from "../../customer-experience.module.css";
import setup from "../quotation-setup.module.css";

import { type QuotationWizardModel } from "./useQuotationWizard";
export function QuotationSummary({ model }: { model: QuotationWizardModel }) {
  const {
    t,
    locale,
    l,
    step,

    propertyType,
    selectedBrands,
    selectedProducts,
    roomTotal,
    recipients,
    totalArea,
    selectedCost,
    requestedDeviceCount,
  } = model;
  return (
    <>
      <aside className={`${styles.quotationSummaryCard} ${setup.quotationSummaryCard}`}>
        <span className={styles.pageEyebrow}>{t("summaryEyebrow")}</span>
        <h2>{step === 1 ? l("summaryProject") : t("summaryTitle")}</h2>
        <div className={styles.quotationSummaryLine}>
          <span>{t("summary.property")}</span>
          <strong>{t(`propertyTypes.${propertyType}`)}</strong>
        </div>
        <div className={styles.quotationSummaryLine}>
          <span>{step === 1 ? l("totalRooms") : t("summary.rooms")}</span>
          <strong>{roomTotal}</strong>
        </div>
        {step === 1 && (
          <>
            <div className={styles.quotationSummaryLine}>
              <span>{l("totalArea")}</span>
              <strong>{totalArea} m²</strong>
            </div>
            <div className={styles.quotationSummaryLine}>
              <span>{l("estimatedCost")}</span>
              <strong>
                {selectedProducts.length ? formatPrice(selectedCost, locale) : l("unknownCost")}
              </strong>
            </div>
          </>
        )}
        <div className={styles.quotationSummaryLine}>
          <span>{t("summary.devices")}</span>
          <strong>{requestedDeviceCount + selectedProducts.length}</strong>
        </div>
        <div className={styles.quotationSummaryLine}>
          <span>{t("summary.brands")}</span>
          <strong>{selectedBrands.length || t("anyBrand")}</strong>
        </div>
        <div className={styles.quotationSummaryLine}>
          <span>{t("summary.recipients")}</span>
          <strong>{recipients.length}</strong>
        </div>
        <div className={styles.quotationSummaryCallout}>
          <Sparkles size={17} />
          <span>{t("summaryNote")}</span>
        </div>
        <div className={styles.quotationSummaryFooter}>
          <span>{t("freeRequestLabel")}</span>
          <strong>{t("free")}</strong>
        </div>
      </aside>
    </>
  );
}
