"use client";

import { StepPanel } from "../CheckoutPanel";

import styles from "../checkout.module.css";

import { type CheckoutModel } from "./useCheckout";
export function ReviewStep({ model }: { model: CheckoutModel }) {
  const {
    t,
    contact,
    address,
    payment,
    notes,
    setNotes,
    setPreparedCart,

    prepared,
    activeStep,
    governorateLabel,
  } = model;
  return (
    <>
      <StepPanel
        number={5}
        title={t("reviewSection")}
        description={prepared ? t("previewReadyTitle") : t("reviewDescription")}
        done={prepared}
        active={activeStep === 4}
      >
        {prepared && (
          <p className={styles.success} role="status">
            {t("previewReadyDescription", {
              name: contact.fullName,
              city: address.city,
              governorate: governorateLabel,
              payment: t(`paymentMethods.${payment}.title`),
            })}
          </p>
        )}
        <details className={styles.notes}>
          <summary>{t("orderNotes")}</summary>
          <label className={styles.field}>
            <span className={styles.srOnly}>{t("orderNotes")}</span>
            <textarea
              rows={3}
              maxLength={1000}
              value={notes}
              onChange={(event) => {
                setNotes(event.target.value);
                setPreparedCart(null);
              }}
              placeholder={t("orderNotesPlaceholder")}
            />
          </label>
        </details>
      </StepPanel>
    </>
  );
}
