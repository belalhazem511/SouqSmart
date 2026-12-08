"use client";

import Image from "@/components/media/DemoImage";
import { useState } from "react";
import { ArrowLeft, ArrowRight, Check, CheckCircle2, ClipboardList, Home, Plus, Minus, Sparkles } from "lucide-react";
import { useLocale, useTranslations } from "next-intl";
import { brandDirectory, companyDirectory } from "@/features/companies/data/companies.data";
import { productCatalog } from "@/features/products/data/products.data";
import { useCustomerExperience } from "../state/CustomerExperienceProvider";
import { formatPrice } from "../utils/format-price";
import { CustomerPageHeader } from "./CustomerPageHeader";
import styles from "../customer-experience.module.css";

const stepKeys = ["property", "rooms", "devices", "installation", "brand", "company", "review", "assistance", "requestDetails"] as const;
type RoomKey = "living" | "bedroom" | "kitchen" | "bathroom" | "office";
const roomKeys: RoomKey[] = ["living", "bedroom", "kitchen", "bathroom", "office"];

export function QuotationWizard() {
  const t = useTranslations("Quotation");
  const itemT = useTranslations("Catalog.items");
  const locale = useLocale();
  const { quotationProductSlugs, addQuotationProduct, removeQuotationProduct } = useCustomerExperience();
  const [step, setStep] = useState(0);
  const [propertyType, setPropertyType] = useState("apartment");
  const [governorate, setGovernorate] = useState("Cairo");
  const [city, setCity] = useState("");
  const [area, setArea] = useState("");
  const [roomCounts, setRoomCounts] = useState<Record<RoomKey, number>>({ living: 1, bedroom: 2, kitchen: 1, bathroom: 1, office: 0 });
  const [installation, setInstallation] = useState("required");
  const [selectedBrands, setSelectedBrands] = useState<string[]>([]);
  const [recipientMode, setRecipientMode] = useState("multiple");
  const [selectedCompanies, setSelectedCompanies] = useState<string[]>(["hazer"]);
  const [assistance, setAssistance] = useState("self");
  const [budget, setBudget] = useState("");
  const [deadline, setDeadline] = useState("");
  const [projectDetails, setProjectDetails] = useState("");
  const [previewCompleted, setPreviewCompleted] = useState(false);
  const BackIcon = locale === "ar" ? ArrowRight : ArrowLeft;
  const NextIcon = locale === "ar" ? ArrowLeft : ArrowRight;
  const selectedProducts = productCatalog.filter((product) => quotationProductSlugs.includes(product.slug));
  const roomTotal = Object.values(roomCounts).reduce((total, quantity) => total + quantity, 0);
  const selectedCompanyNames = companyDirectory.filter((company) => selectedCompanies.includes(company.slug)).map((company) => company.name);
  const recipients = recipientMode === "eligible" ? companyDirectory.map((company) => company.name) : selectedCompanyNames;

  function updateRoom(key: RoomKey, delta: number) {
    setRoomCounts((current) => ({ ...current, [key]: Math.max(0, Math.min(20, current[key] + delta)) }));
  }

  function toggleBrand(name: string) {
    setSelectedBrands((current) => current.includes(name) ? current.filter((brand) => brand !== name) : [...current, name]);
  }

  function toggleCompany(slug: string) {
    setSelectedCompanies((current) => {
      if (recipientMode === "one") return current.includes(slug) ? [] : [slug];
      return current.includes(slug) ? current.filter((item) => item !== slug) : [...current, slug];
    });
  }

  function goNext() {
    if (step < stepKeys.length - 1) setStep((current) => current + 1);
    else setPreviewCompleted(true);
  }

  return (
    <main className={styles.customerPage}>
      <CustomerPageHeader eyebrow={t("eyebrow")} title={t("title")} description={t("description")} />
      <div className={styles.quotationWorkspace}>
        <div className={styles.quotationProgress} aria-label={t("progressLabel")}>
          {stepKeys.map((key, index) => (
            <button type="button" key={key} className={`${styles.quotationProgressStep} ${index === step ? styles.quotationProgressActive : ""} ${index < step ? styles.quotationProgressDone : ""}`} onClick={() => setStep(index)} aria-current={index === step ? "step" : undefined}>
              <span>{index < step ? <Check size={13} /> : index + 1}</span>
              <small>{t(`steps.${key}`)}</small>
            </button>
          ))}
        </div>

        <div className={styles.quotationLayout}>
          <section className={styles.quotationStepCard}>
            <div className={styles.quotationStepHeading}>
              <span className={styles.panelIcon}><ClipboardList size={19} /></span>
              <div><span className={styles.pageEyebrow}>{t("stepOf", { current: step + 1, total: stepKeys.length })}</span><h2>{t(`stepTitles.${stepKeys[step]}`)}</h2><p>{t(`stepDescriptions.${stepKeys[step]}`)}</p></div>
            </div>

            {step === 0 && (
              <div className={styles.wizardContent}>
                <div className={styles.optionGrid}>
                  {(["apartment", "villa", "office", "commercial"] as const).map((type) => (
                    <button type="button" key={type} className={`${styles.propertyTypeCard} ${propertyType === type ? styles.propertyTypeCardActive : ""}`} onClick={() => setPropertyType(type)} aria-pressed={propertyType === type}>
                      <Home size={22} /><strong>{t(`propertyTypes.${type}`)}</strong><span>{propertyType === type ? t("selected") : t("select")}</span>
                    </button>
                  ))}
                </div>
                <div className={styles.formGrid}>
                  <label className={styles.formField}><span>{t("governorate")}</span><select value={governorate} onChange={(event) => setGovernorate(event.target.value)}><option value="Cairo">{t("governorates.cairo")}</option><option value="Giza">{t("governorates.giza")}</option><option value="Alexandria">{t("governorates.alexandria")}</option><option value="Other">{t("governorates.other")}</option></select></label>
                  <label className={styles.formField}><span>{t("city")}</span><input value={city} onChange={(event) => setCity(event.target.value)} placeholder={t("cityPlaceholder")} /></label>
                  <label className={`${styles.formField} ${styles.formFieldWide}`}><span>{t("area")}</span><input value={area} onChange={(event) => setArea(event.target.value)} placeholder={t("areaPlaceholder")} /></label>
                </div>
              </div>
            )}

            {step === 1 && (
              <div className={styles.wizardContent}>
                <div className={styles.roomSummary}><strong>{t("roomsSelected", { count: roomTotal })}</strong><span>{t("roomSummaryHint")}</span></div>
                <div className={styles.roomList}>
                  {roomKeys.map((key) => (
                    <div className={styles.roomRow} key={key}><div><strong>{t(`rooms.${key}`)}</strong><small>{t("roomQuantityHint")}</small></div><div className={styles.quantityControl}><button type="button" onClick={() => updateRoom(key, -1)} disabled={roomCounts[key] === 0} aria-label={t("decreaseRoom")}><Minus size={14} /></button><output>{roomCounts[key]}</output><button type="button" onClick={() => updateRoom(key, 1)} aria-label={t("increaseRoom")}><Plus size={14} /></button></div></div>
                  ))}
                </div>
              </div>
            )}

            {step === 2 && (
              <div className={styles.wizardContent}>
                <div className={styles.wizardHint}>{t("devicesHint", { count: quotationProductSlugs.length })}</div>
                <div className={styles.deviceSelectGrid}>
                  {productCatalog.map((product) => {
                    const selected = quotationProductSlugs.includes(product.slug);
                    return (
                      <label className={`${styles.deviceSelectCard} ${selected ? styles.deviceSelectCardActive : ""}`} key={product.slug}>
                        <input type="checkbox" checked={selected} onChange={() => selected ? removeQuotationProduct(product.slug) : addQuotationProduct(product.slug)} />
                        <Image src={product.image} alt={itemT(`${product.messageKey}.title`)} width={88} height={76} />
                        <span><strong>{itemT(`${product.messageKey}.title`)}</strong><small>{product.brand} · {formatPrice(product.offers[0]?.price ?? 0, locale)}</small></span>
                      </label>
                    );
                  })}
                </div>
              </div>
            )}

            {step === 3 && (
              <div className={styles.wizardContent}>
                <div className={styles.choiceList}>
                  {(["required", "notRequired", "undecided"] as const).map((value) => (
                    <label className={`${styles.choiceCard} ${installation === value ? styles.choiceCardActive : ""}`} key={value}><input type="radio" name="installation" checked={installation === value} onChange={() => setInstallation(value)} /><span><strong>{t(`installationOptions.${value}.title`)}</strong><small>{t(`installationOptions.${value}.description`)}</small></span></label>
                  ))}
                </div>
              </div>
            )}

            {step === 4 && (
              <div className={styles.wizardContent}>
                <p className={styles.wizardHint}>{t("brandHint")}</p>
                <div className={styles.brandChoiceGrid}>
                  {brandDirectory.map((brand) => (
                    <label className={`${styles.brandChoice} ${selectedBrands.includes(brand.name) ? styles.brandChoiceActive : ""}`} key={brand.slug}><input type="checkbox" checked={selectedBrands.includes(brand.name)} onChange={() => toggleBrand(brand.name)} /><span className={styles.brandChoiceMark}>{brand.name.slice(0, 1)}</span><span><strong>{brand.name}</strong><small>{t("productsAvailable", { count: brand.productCount })}</small></span></label>
                  ))}
                </div>
              </div>
            )}

            {step === 5 && (
              <div className={styles.wizardContent}>
                <div className={styles.choiceList}>
                  {(["one", "multiple", "eligible"] as const).map((mode) => (
                    <label className={`${styles.choiceCard} ${recipientMode === mode ? styles.choiceCardActive : ""}`} key={mode}><input type="radio" name="recipientMode" checked={recipientMode === mode} onChange={() => { setRecipientMode(mode); if (mode === "one") setSelectedCompanies((current) => current.slice(0, 1)); }} /><span><strong>{t(`recipientModes.${mode}.title`)}</strong><small>{t(`recipientModes.${mode}.description`)}</small></span></label>
                  ))}
                </div>
                {recipientMode !== "eligible" && <div className={styles.companySelectGrid}>{companyDirectory.map((company) => <label className={`${styles.companySelectCard} ${selectedCompanies.includes(company.slug) ? styles.companySelectCardActive : ""}`} key={company.slug}><input type="checkbox" checked={selectedCompanies.includes(company.slug)} onChange={() => toggleCompany(company.slug)} /><span className={styles.sellerAvatar}>{company.initial}</span><span><strong>{company.name}</strong><small>{t("previewSeller", { count: company.productCount })}</small></span></label>)}</div>}
                {recipientMode === "eligible" && <div className={styles.previewNotice}>{t("eligibleCompaniesNote", { count: companyDirectory.length })}</div>}
              </div>
            )}

            {step === 6 && (
              <div className={styles.wizardContent}>
                <div className={styles.reviewSummaryGrid}>
                  <div><small>{t("review.property")}</small><strong>{t(`propertyTypes.${propertyType}`)}</strong><span>{city || t("notSpecified")}, {t(`governorates.${governorate.toLowerCase() === "cairo" ? "cairo" : governorate.toLowerCase() === "giza" ? "giza" : governorate.toLowerCase() === "alexandria" ? "alexandria" : "other"}`)}</span></div>
                  <div><small>{t("review.rooms")}</small><strong>{roomTotal}</strong><span>{t("roomTypesCount", { count: roomKeys.filter((key) => roomCounts[key] > 0).length })}</span></div>
                  <div><small>{t("review.devices")}</small><strong>{selectedProducts.length}</strong><span>{selectedProducts.map((product) => product.brand).join(", ") || t("noneSelected")}</span></div>
                  <div><small>{t("review.installation")}</small><strong>{t(`installationOptions.${installation}.title`)}</strong></div>
                  <div><small>{t("review.brands")}</small><strong>{selectedBrands.join(", ") || t("anyBrand")}</strong></div>
                  <div><small>{t("review.recipients")}</small><strong>{recipientMode === "eligible" ? t("allEligible") : selectedCompanyNames.join(", ") || t("noneSelected")}</strong></div>
                </div>
              </div>
            )}

            {step === 7 && (
              <div className={styles.wizardContent}>
                <div className={styles.choiceList}>
                  <label className={`${styles.choiceCard} ${assistance === "self" ? styles.choiceCardActive : ""}`}><input type="radio" name="assistance" checked={assistance === "self"} onChange={() => setAssistance("self")} /><span><strong>{t("assistanceOptions.self.title")}</strong><small>{t("assistanceOptions.self.description")}</small></span></label>
                  <label className={`${styles.choiceCard} ${assistance === "advanced" ? styles.choiceCardActive : ""}`}><input type="radio" name="assistance" checked={assistance === "advanced"} onChange={() => setAssistance("advanced")} /><span><strong>{t("assistanceOptions.advanced.title")}</strong><small>{t("assistanceOptions.advanced.description")}</small><em>{t("paidServiceLabel")}</em></span></label>
                </div>
                <div className={styles.previewNotice}><Sparkles size={17} /> {t("consultationPricingNote")}</div>
              </div>
            )}

            {step === 8 && (
              <div className={styles.wizardContent}>
                <div className={styles.formGrid}>
                  <label className={styles.formField}><span>{t("budget")}</span><input value={budget} onChange={(event) => setBudget(event.target.value)} placeholder={t("budgetPlaceholder")} /></label>
                  <label className={styles.formField}><span>{t("deadline")}</span><input type="date" value={deadline} onChange={(event) => setDeadline(event.target.value)} /></label>
                  <label className={`${styles.formField} ${styles.formFieldWide}`}><span>{t("projectDetails")}</span><textarea rows={5} value={projectDetails} onChange={(event) => setProjectDetails(event.target.value)} placeholder={t("projectDetailsPlaceholder")} /></label>
                </div>
                <div className={styles.registrationGate}><LockKeyholeIcon /><div><strong>{t("registrationRequiredTitle")}</strong><p>{t("registrationRequiredDescription")}</p></div></div>
              </div>
            )}

            <footer className={styles.wizardFooter}>
              <button type="button" className={styles.secondaryButton} onClick={() => setStep((current) => Math.max(0, current - 1))} disabled={step === 0}><BackIcon size={16} /> {t("back")}</button>
              <button type="button" className={styles.primaryButton} onClick={goNext}>{step === stepKeys.length - 1 ? t("completePreview") : t("continue")} {step === stepKeys.length - 1 ? <CheckCircle2 size={16} /> : <NextIcon size={16} />}</button>
            </footer>
            {previewCompleted && <div className={styles.inlineSuccess} role="status"><CheckCircle2 size={19} /><div><strong>{t("previewCompletedTitle")}</strong><p>{t("previewCompletedDescription", { recipients: recipients.length, rooms: roomTotal })}</p></div></div>}
            <p className={styles.formDisclaimer}>{t("noRequestSubmitted")}</p>
          </section>

          <aside className={styles.quotationSummaryCard}>
            <span className={styles.pageEyebrow}>{t("summaryEyebrow")}</span>
            <h2>{t("summaryTitle")}</h2>
            <div className={styles.quotationSummaryLine}><span>{t("summary.property")}</span><strong>{t(`propertyTypes.${propertyType}`)}</strong></div>
            <div className={styles.quotationSummaryLine}><span>{t("summary.rooms")}</span><strong>{roomTotal}</strong></div>
            <div className={styles.quotationSummaryLine}><span>{t("summary.devices")}</span><strong>{selectedProducts.length}</strong></div>
            <div className={styles.quotationSummaryLine}><span>{t("summary.brands")}</span><strong>{selectedBrands.length || t("anyBrand")}</strong></div>
            <div className={styles.quotationSummaryLine}><span>{t("summary.recipients")}</span><strong>{recipients.length}</strong></div>
            <div className={styles.quotationSummaryCallout}><Sparkles size={17} /><span>{t("summaryNote")}</span></div>
            <div className={styles.quotationSummaryFooter}><span>{t("freeRequestLabel")}</span><strong>{t("free")}</strong></div>
          </aside>
        </div>
      </div>
    </main>
  );
}

function LockKeyholeIcon() {
  return <span className={styles.registrationGateIcon}><CheckCircle2 size={18} /></span>;
}
