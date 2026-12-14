"use client";

import { Check, ClipboardList } from "lucide-react";
import { CustomerPageHeader } from "./CustomerPageHeader";
import styles from "../customer-experience.module.css";
import setup from "./quotation-setup.module.css";

import { QuotationReviewStage } from "./QuotationReviewStage";
import { DevicesStage, BrandStage, CompanyStage } from "./QuotationSelectionStages";

import { useQuotationWizard } from "./wizard/useQuotationWizard";
import { QuotationForm } from "./wizard/QuotationForm";
import { QuotationSummary } from "./wizard/QuotationSummary";
import { stepKeys } from "./wizard/useQuotationWizard";
export function QuotationWizard({
  initialCompany,
  initialStep = 0,
}: { initialCompany?: string; initialStep?: number } = {}) {
  const model = useQuotationWizard({ initialCompany, initialStep });
  const {
    t,
    l,
    step,
    setStep,
    property,
    rooms,
    devicePlan,
    setDevicePlan,
    installationDetails,
    updateRooms,
    installation,
    selectedBrands,
    setSelectedBrands,
    selectedCompanies,
    setSelectedCompanies,
    assistance,
    budget,
    setBudget,
    deadline,
    projectDetails,
    contact,
    setContact,
    selectedProducts,
    setupStep,
    visibleSteps,
    stageNavigation,
  } = model;
  if (step === 6)
    return (
      <main className={`${styles.customerPage} ${setup.wizard}`} data-quotation-step="review">
        <QuotationReviewStage
          property={property}
          rooms={rooms}
          plan={devicePlan}
          brands={selectedBrands}
          companies={selectedCompanies}
          installation={installation}
          installationDetails={installationDetails}
          contact={contact}
          onContact={setContact}
          extraProducts={selectedProducts.map((product) => `${product.brand} ${product.model}`)}
          optionalNotes={[
            budget ? `${t("budget")}: ${budget}` : "",
            deadline ? `${t("deadline")}: ${deadline}` : "",
            projectDetails,
            assistance === "advanced" ? t("assistanceOptions.advanced.title") : "",
          ].filter(Boolean)}
          onBack={() => setStep(5)}
          onJump={setStep}
        />
      </main>
    );
  if (step === 2 || step === 4 || step === 5)
    return (
      <main
        className={`${styles.customerPage} ${setup.wizard}`}
        data-quotation-step={stepKeys[step]}
      >
        {step === 2 && (
          <DevicesStage
            {...stageNavigation}
            rooms={rooms}
            onRooms={updateRooms}
            plan={devicePlan}
            onPlan={setDevicePlan}
            extraProducts={selectedProducts.length}
          />
        )}
        {step === 4 && (
          <BrandStage
            {...stageNavigation}
            selected={selectedBrands}
            onSelect={setSelectedBrands}
            budget={budget}
            onBudget={setBudget}
            property={property}
            rooms={rooms}
            plan={devicePlan}
          />
        )}
        {step === 5 && (
          <CompanyStage
            {...stageNavigation}
            selected={selectedCompanies}
            onSelect={(slug) => setSelectedCompanies([slug])}
            brands={selectedBrands}
            location={property.location}
          />
        )}
      </main>
    );

  return (
    <main className={`${styles.customerPage} ${setup.wizard}`} data-quotation-step={stepKeys[step]}>
      {setupStep ? (
        <header className={`${setup.heading} ${step === 0 ? setup.navyHeading : ""}`}>
          <span className={setup.headingIcon}>
            <ClipboardList size={32} />
          </span>
          <div>
            <h1>{l("createTitle")}</h1>
            <p>{l("createDescription")}</p>
          </div>
        </header>
      ) : (
        <CustomerPageHeader
          eyebrow={t("eyebrow")}
          title={t("title")}
          description={t("description")}
        />
      )}
      <div className={`${styles.quotationWorkspace} ${setup.quotationWorkspace}`}>
        <div
          className={`${styles.quotationProgress} ${setup.quotationProgress}`}
          aria-label={t("progressLabel")}
        >
          {visibleSteps.map((key, index) => (
            <button
              type="button"
              key={key}
              className={`${styles.quotationProgressStep} ${index === step ? styles.quotationProgressActive : ""} ${index < step ? styles.quotationProgressDone : ""}`}
              onClick={() => setStep(index)}
              aria-current={index === step ? "step" : undefined}
            >
              <span>{index < step ? <Check size={13} /> : index + 1}</span>
              <small>{t(`steps.${key}`)}</small>
            </button>
          ))}
        </div>

        <div className={`${styles.quotationLayout} ${setup.quotationLayout}`}>
          <QuotationForm model={model} />

          {step !== 0 && step !== 3 && <QuotationSummary model={model} />}
        </div>
      </div>
    </main>
  );
}
