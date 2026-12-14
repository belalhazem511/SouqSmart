"use client";

import { CheckoutSummary } from "./CheckoutSummary";
import { Check, CreditCard, ShoppingCart } from "lucide-react";
import { Link } from "@/i18n/navigation";

import common from "../customer-experience.module.css";
import styles from "./checkout.module.css";

import { useCheckout } from "./checkout/useCheckout";
import { ContactStep } from "./checkout/ContactStep";
import { AddressStep } from "./checkout/AddressStep";
import { ShippingStep } from "./checkout/ShippingStep";
import { PaymentStep } from "./checkout/PaymentStep";
import { ReviewStep } from "./checkout/ReviewStep";
import { type CheckoutPreviewSeed } from "./checkout/useCheckout";
export type { CheckoutPreviewSeed };
export function CheckoutPage({
  seller,
  referenceSeed,
}: { seller?: string; referenceSeed?: CheckoutPreviewSeed } = {}) {
  const model = useCheckout({ seller, referenceSeed });
  const {
    t,
    NextIcon,
    orderError,

    showValidation,
    sellerGroups,
    group,
    activeSeller,
    available,
    prepared,
    completed,
    activeStep,
    placeOrder,
    prepare,
  } = model;
  const breadcrumb = (
    <nav className={styles.breadcrumb} aria-label={t("breadcrumb")}>
      <Link href="/">{t("home")}</Link>
      <NextIcon size={12} />
      <Link href="/cart">{t("cartLabel")}</Link>
      <NextIcon size={12} />
      <span>{t("title")}</span>
    </nav>
  );
  return (
    <main className={styles.page}>
      {breadcrumb}
      <header className={styles.heading}>
        <h1>
          <ShoppingCart size={30} />
          {t("title")}
        </h1>
        <p>{activeSeller ? t("sellerDescription", { name: activeSeller }) : t("description")}</p>
      </header>
      {!available || !group ? (
        <section className={common.emptyState}>
          <span className={common.emptyStateIcon}>
            <CreditCard size={30} />
          </span>
          <h2>{sellerGroups.length > 1 && !activeSeller ? t("chooseSeller") : t("emptyTitle")}</h2>
          <p>
            {sellerGroups.length > 1 && !activeSeller
              ? t("chooseSellerDescription")
              : t("emptyDescription")}
          </p>
          <Link href="/cart" className={common.primaryLink}>
            {t("backToCart")}
            <NextIcon size={16} />
          </Link>
        </section>
      ) : (
        <>
          <div className={styles.progress} aria-label={t("stepsLabel")}>
            {(["contact", "address", "shipping", "payment", "review"] as const).map(
              (key, index) => (
                <div
                  className={styles.progressStep}
                  key={key}
                  data-done={completed[index]}
                  data-active={index === activeStep}
                >
                  <span>{completed[index] ? <Check size={16} /> : index + 1}</span>
                  <strong>{t(`steps.${key}`)}</strong>
                </div>
              ),
            )}
          </div>
          <div className={styles.layout}>
            <div className={styles.stack}>
              <ContactStep model={model} />
              <AddressStep model={model} />
              <ShippingStep model={model} />
              <PaymentStep model={model} />
              <ReviewStep model={model} />
            </div>
            <CheckoutSummary
              group={group}
              prepare={prepare}
              placeOrder={placeOrder}
              orderError={orderError}
              prepared={prepared}
              showValidation={showValidation}
            />
          </div>
        </>
      )}
    </main>
  );
}
