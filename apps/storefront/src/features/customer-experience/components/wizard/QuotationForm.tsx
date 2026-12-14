"use client";

import { CheckCircle2, ClipboardList, Sparkles, Wrench } from "lucide-react";
import styles from "../../customer-experience.module.css";
import setup from "../quotation-setup.module.css";
import { PropertyStep, RoomsStep, InstallationStep } from "../QuotationSetupSteps";

import { type QuotationWizardModel } from "./useQuotationWizard";
import { stepKeys } from "./useQuotationWizard";
export function QuotationForm({ model }: { model: QuotationWizardModel }) {
  const {
    t,
    l,
    step,
    setStep,
    property,
    setProperty,
    rooms,
    installationDetails,
    setInstallationDetails,
    updateRooms,
    installation,
    setInstallation,
    assistance,
    setAssistance,
    budget,
    setBudget,
    deadline,
    setDeadline,
    projectDetails,
    setProjectDetails,
    BackIcon,
    NextIcon,
    setupStep,
    goNext,
  } = model;
  return (
    <>
      <section className={`${styles.quotationStepCard} ${setup.quotationStepCard}`}>
        <div className={`${styles.quotationStepHeading} ${setup.quotationStepHeading}`}>
          {step !== 0 && (
            <span className={styles.panelIcon}>
              {step === 3 ? <Wrench size={19} /> : <ClipboardList size={19} />}
            </span>
          )}
          <div>
            <h2>
              {step === 0
                ? l("propertyTitle")
                : step === 1
                  ? l("roomsStepTitle")
                  : step === 3
                    ? l("installationTitle")
                    : t(`stepTitles.${stepKeys[step]}`)}
            </h2>
            <p>{t(`stepDescriptions.${stepKeys[step]}`)}</p>
          </div>
        </div>

        {step === 0 && <PropertyStep value={property} onChange={setProperty} />}

        {step === 1 && <RoomsStep rooms={rooms} onChange={updateRooms} />}

        {step === 3 && (
          <InstallationStep
            scope={installation}
            setScope={setInstallation}
            value={installationDetails}
            onChange={setInstallationDetails}
          />
        )}

        {step === 7 && (
          <div className={styles.wizardContent}>
            <div className={styles.choiceList}>
              <label
                className={`${styles.choiceCard} ${assistance === "self" ? styles.choiceCardActive : ""}`}
              >
                <input
                  type="radio"
                  name="assistance"
                  checked={assistance === "self"}
                  onChange={() => setAssistance("self")}
                />
                <span>
                  <strong>{t("assistanceOptions.self.title")}</strong>
                  <small>{t("assistanceOptions.self.description")}</small>
                </span>
              </label>
              <label
                className={`${styles.choiceCard} ${assistance === "advanced" ? styles.choiceCardActive : ""}`}
              >
                <input
                  type="radio"
                  name="assistance"
                  checked={assistance === "advanced"}
                  onChange={() => setAssistance("advanced")}
                />
                <span>
                  <strong>{t("assistanceOptions.advanced.title")}</strong>
                  <small>{t("assistanceOptions.advanced.description")}</small>
                  <em>{t("paidServiceLabel")}</em>
                </span>
              </label>
            </div>
            <div className={styles.previewNotice}>
              <Sparkles size={17} /> {t("consultationPricingNote")}
            </div>
          </div>
        )}

        {step === 8 && (
          <div className={styles.wizardContent}>
            <div className={styles.formGrid}>
              <label className={styles.formField}>
                <span>{t("budget")}</span>
                <input
                  value={budget}
                  onChange={(event) => setBudget(event.target.value)}
                  placeholder={t("budgetPlaceholder")}
                />
              </label>
              <label className={styles.formField}>
                <span>{t("deadline")}</span>
                <input
                  type="date"
                  value={deadline}
                  onChange={(event) => setDeadline(event.target.value)}
                />
              </label>
              <label className={`${styles.formField} ${styles.formFieldWide}`}>
                <span>{t("projectDetails")}</span>
                <textarea
                  rows={5}
                  value={projectDetails}
                  onChange={(event) => setProjectDetails(event.target.value)}
                  placeholder={t("projectDetailsPlaceholder")}
                />
              </label>
            </div>
            <div className={styles.registrationGate}>
              <LockKeyholeIcon />
              <div>
                <strong>{t("registrationRequiredTitle")}</strong>
                <p>{t("registrationRequiredDescription")}</p>
              </div>
            </div>
          </div>
        )}

        <footer className={`${styles.wizardFooter} ${setup.wizardFooter}`}>
          {step !== 0 && (
            <button
              type="button"
              className={styles.secondaryButton}
              onClick={() => setStep((current) => Math.max(0, current - 1))}
            >
              <BackIcon size={16} /> {t("back")}
            </button>
          )}
          <button type="button" className={styles.primaryButton} onClick={goNext}>
            {step === stepKeys.length - 1
              ? t("stepTitles.review")
              : setupStep
                ? l("next")
                : t("continue")}{" "}
            {step === stepKeys.length - 1 ? <CheckCircle2 size={16} /> : <NextIcon size={16} />}
          </button>
        </footer>
        <p className={`${styles.formDisclaimer} ${setup.formDisclaimer}`}>
          {t("noRequestSubmitted")}
        </p>
      </section>
    </>
  );
}
function LockKeyholeIcon() {
  return (
    <span className={styles.registrationGateIcon}>
      <CheckCircle2 size={18} />
    </span>
  );
}
