"use client";

import { StepPanel } from "../CheckoutPanel";
import { Building2, CreditCard, Wallet } from "lucide-react";

import styles from "../checkout.module.css";

import { type CheckoutModel } from "./useCheckout";
export function PaymentStep({ model }: { model: CheckoutModel }) {
  const { t, payment, setPayment, setPreparedCart, prepared, activeStep } = model;
  return (
    <>
      <StepPanel
        number={4}
        title={t("paymentSection")}
        description={t("paymentDescription")}
        active={activeStep === 3}
        done={prepared}
      >
        <div className={styles.paymentChoices}>
          {(["online", "cod"] as const).map((method) => (
            <label className={styles.choice} data-selected={payment === method} key={method}>
              <input
                type="radio"
                name="payment"
                checked={payment === method}
                onChange={() => {
                  setPayment(method);
                  setPreparedCart(null);
                }}
              />
              {method === "online" ? <CreditCard size={25} /> : <Wallet size={25} />}
              <span>
                <strong>{t(`paymentMethods.${method}.title`)}</strong>
                <small>{t(`paymentMethods.${method}.description`)}</small>
              </span>
            </label>
          ))}
        </div>
        <details className={styles.otherPayment} open={payment === "bank" || undefined}>
          <summary>{t("otherPaymentMethods")}</summary>
          <label className={styles.choice} data-selected={payment === "bank"}>
            <input
              type="radio"
              name="payment"
              checked={payment === "bank"}
              onChange={() => {
                setPayment("bank");
                setPreparedCart(null);
              }}
            />
            <Building2 size={25} />
            <span>
              <strong>{t("paymentMethods.bank.title")}</strong>
              <small>{t("paymentMethods.bank.description")}</small>
            </span>
          </label>
        </details>
      </StepPanel>
    </>
  );
}
