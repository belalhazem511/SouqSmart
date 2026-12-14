"use client";

import { StepPanel } from "../CheckoutPanel";
import { Mail, Phone, UserRound } from "lucide-react";

import styles from "../checkout.module.css";

import { type CheckoutModel } from "./useCheckout";
export function ContactStep({ model }: { model: CheckoutModel }) {
  const { t, contact, setContact, editing, saved, activeStep, edit, save } = model;
  return (
    <>
      <StepPanel
        number={1}
        title={t("contactTitle")}
        description={t("contactDescription")}
        done={saved.contact}
        active={activeStep === 0}
        editLabel={t("edit")}
        onEdit={saved.contact ? () => edit("contact") : undefined}
      >
        {editing === "contact" ? (
          <form className={styles.fields} onSubmit={(event) => save(event, "contact")}>
            <label className={styles.field}>
              <span>{t("fullName")}</span>
              <input
                required
                maxLength={120}
                autoComplete="name"
                value={contact.fullName}
                onChange={(event) => setContact({ ...contact, fullName: event.target.value })}
              />
            </label>
            <label className={styles.field}>
              <span>{t("phone")}</span>
              <input
                required
                maxLength={40}
                type="tel"
                autoComplete="tel"
                value={contact.phone}
                onChange={(event) => setContact({ ...contact, phone: event.target.value })}
              />
            </label>
            <label className={`${styles.field} ${styles.wide}`}>
              <span>{t("email")}</span>
              <input
                required
                maxLength={254}
                type="email"
                autoComplete="email"
                value={contact.email}
                onChange={(event) => setContact({ ...contact, email: event.target.value })}
              />
            </label>
            <button type="submit" className={styles.save}>
              {t("saveAndContinue")}
            </button>
          </form>
        ) : saved.contact ? (
          <div className={styles.contactSummary}>
            <span>
              <UserRound size={17} />
              {contact.fullName}
            </span>
            <span>
              <Phone size={17} />
              {contact.phone}
            </span>
            <span>
              <Mail size={17} />
              {contact.email}
            </span>
          </div>
        ) : (
          <button type="button" className={styles.edit} onClick={() => edit("contact")}>
            {t("edit")}
          </button>
        )}
      </StepPanel>
    </>
  );
}
