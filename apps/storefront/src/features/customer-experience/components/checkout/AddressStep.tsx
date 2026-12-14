"use client";

import { StepPanel } from "../CheckoutPanel";
import { MapPin } from "lucide-react";

import styles from "../checkout.module.css";

import { type CheckoutModel } from "./useCheckout";
export function AddressStep({ model }: { model: CheckoutModel }) {
  const { t, address, setAddress, editing, saved, activeStep, governorateLabel, edit, save } =
    model;
  return (
    <>
      <StepPanel
        number={2}
        title={t("addressTitle")}
        description={t("deliveryDescription")}
        done={saved.address}
        active={activeStep === 1}
        editLabel={t("edit")}
        onEdit={saved.address ? () => edit("address") : undefined}
      >
        {editing === "address" ? (
          <form className={styles.fields} onSubmit={(event) => save(event, "address")}>
            <label className={styles.field}>
              <span>{t("governorate")}</span>
              <select
                value={address.governorate}
                onChange={(event) => setAddress({ ...address, governorate: event.target.value })}
              >
                {["Cairo", "Giza", "Alexandria", "Other"].map((value) => (
                  <option key={value} value={value}>
                    {t(`governorates.${value.toLowerCase()}`)}
                  </option>
                ))}
              </select>
            </label>
            <label className={styles.field}>
              <span>{t("city")}</span>
              <input
                required
                maxLength={100}
                autoComplete="address-level2"
                value={address.city}
                onChange={(event) => setAddress({ ...address, city: event.target.value })}
              />
            </label>
            <label className={`${styles.field} ${styles.wide}`}>
              <span>{t("address")}</span>
              <input
                required
                maxLength={300}
                autoComplete="street-address"
                value={address.address}
                onChange={(event) => setAddress({ ...address, address: event.target.value })}
              />
            </label>
            <button type="submit" className={styles.save}>
              {t("saveAndContinue")}
            </button>
          </form>
        ) : saved.address ? (
          <div className={styles.addressSummary}>
            <MapPin size={24} />
            <div>
              <strong>
                {address.city}, {governorateLabel}
              </strong>
              <small>{address.address}</small>
            </div>
          </div>
        ) : (
          <button className={styles.edit} type="button" onClick={() => edit("address")}>
            {t("edit")}
          </button>
        )}
      </StepPanel>
    </>
  );
}
