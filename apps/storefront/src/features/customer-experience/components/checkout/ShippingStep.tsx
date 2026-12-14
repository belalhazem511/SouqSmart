"use client";

import { StepPanel } from "../CheckoutPanel";
import { Truck } from "lucide-react";

import styles from "../checkout.module.css";

import { type CheckoutModel } from "./useCheckout";
export function ShippingStep({ model }: { model: CheckoutModel }) {
  const { t, shipping, setShipping, editing, saved, activeStep, edit, save } = model;
  return (
    <>
      <StepPanel
        number={3}
        title={t("shippingSection")}
        description={t("shippingHint")}
        done={saved.shipping}
        active={activeStep === 2}
        editLabel={t("edit")}
        onEdit={saved.shipping ? () => edit("shipping") : undefined}
      >
        {editing === "shipping" ? (
          <form className={styles.shippingForm} onSubmit={(event) => save(event, "shipping")}>
            {(["confirm", "platform", "seller"] as const).map((method) => (
              <label className={styles.choice} data-selected={shipping === method} key={method}>
                <input
                  type="radio"
                  name="shipping"
                  checked={shipping === method}
                  onChange={() => setShipping(method)}
                />
                <span>
                  <strong>{t(`shippingMethods.${method}.title`)}</strong>
                  <small>{t(`shippingMethods.${method}.description`)}</small>
                </span>
              </label>
            ))}
            <button type="submit" className={styles.save}>
              {t("saveAndContinue")}
            </button>
          </form>
        ) : saved.shipping ? (
          <div className={styles.shippingSummary}>
            <Truck size={25} />
            <div>
              <strong>{t(`shippingMethods.${shipping}.title`)}</strong>
              <small>{t("calculatedAfterValidation")}</small>
            </div>
          </div>
        ) : (
          <button type="button" className={styles.edit} onClick={() => edit("shipping")}>
            {t("edit")}
          </button>
        )}
      </StepPanel>
    </>
  );
}
