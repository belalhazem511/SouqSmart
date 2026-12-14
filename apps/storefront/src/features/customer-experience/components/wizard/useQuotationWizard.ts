"use client";

import { useState } from "react";
import { ArrowLeft, ArrowRight } from "lucide-react";
import { useLocale, useTranslations } from "next-intl";
import { companyDirectory } from "@/features/companies/data/companies.data";
import { productCatalog } from "@/features/products/data/products.data";
import { useCustomerExperience } from "../../state/CustomerExperienceProvider";
import { type PropertySetup, type RoomEntry, type InstallationSetup } from "../QuotationSetupSteps";

import { type ReviewContact } from "../QuotationReviewStage";
import { summarizeNeeds, type DevicePlan } from "../QuotationSelectionStages";

export const stepKeys = [
  "property",
  "rooms",
  "devices",
  "installation",
  "brand",
  "company",
  "review",
  "assistance",
  "requestDetails",
] as const;

export function useQuotationWizard({
  initialCompany,
  initialStep = 0,
}: { initialCompany?: string; initialStep?: number } = {}) {
  const t = useTranslations("Quotation");
  const locale = useLocale();
  const l = useTranslations("Quotation.layout");
  const { quotationProductSlugs } = useCustomerExperience();
  const [step, setStep] = useState(() =>
    Number.isInteger(initialStep) && initialStep >= 0 && initialStep <= 6 ? initialStep : 0,
  );
  const [property, setProperty] = useState<PropertySetup>({
    type: "apartment",
    location: "",
    size: "",
    finishing: "full",
  });
  const [rooms, setRooms] = useState<RoomEntry[]>(() => [
    { id: 1, name: t("rooms.living"), quantity: 1, area: "", notes: "" },
    { id: 2, name: `${t("rooms.bedroom")} 1`, quantity: 1, area: "", notes: "" },
    { id: 3, name: `${t("rooms.bedroom")} 2`, quantity: 1, area: "", notes: "" },
    { id: 4, name: t("rooms.kitchen"), quantity: 1, area: "", notes: "" },
  ]);
  const [devicePlan, setDevicePlan] = useState<DevicePlan>({});
  const [installationDetails, setInstallationDetails] = useState<InstallationSetup>({
    neutral: "unsure",
    existing: "",
    notes: "",
    files: [],
  });
  function updateRooms(next: RoomEntry[]) {
    setRooms(next);
    const ids = new Set(next.map((room) => room.id));
    setDevicePlan((current) =>
      Object.fromEntries(Object.entries(current).filter(([id]) => ids.has(Number(id)))),
    );
  }
  const propertyType = property.type;
  const [installation, setInstallation] = useState("required");
  const [selectedBrands, setSelectedBrands] = useState<string[]>([]);
  const [selectedCompanies, setSelectedCompanies] = useState<string[]>(() =>
    initialCompany && companyDirectory.some((company) => company.slug === initialCompany)
      ? [initialCompany]
      : ["hazer"],
  );
  const [assistance, setAssistance] = useState("self");
  const [budget, setBudget] = useState("");
  const [deadline, setDeadline] = useState("");
  const [projectDetails, setProjectDetails] = useState("");
  const [contact, setContact] = useState<ReviewContact>({
    name: "",
    phone: "",
    email: "",
    method: "both",
  });
  const BackIcon = locale === "ar" ? ArrowRight : ArrowLeft;
  const NextIcon = locale === "ar" ? ArrowLeft : ArrowRight;
  const selectedProducts = productCatalog.filter((product) =>
    quotationProductSlugs.includes(product.slug),
  );
  const roomTotal = rooms.reduce((total, room) => total + room.quantity, 0);
  const selectedCompanyNames = companyDirectory
    .filter((company) => selectedCompanies.includes(company.slug))
    .map((company) => company.name);
  const recipients = selectedCompanyNames;

  const totalArea = rooms.reduce(
    (sum, room) => sum + Math.max(0, Number(room.area) || 0) * room.quantity,
    0,
  );
  const selectedCost = selectedProducts.reduce(
    (sum, product) => sum + (product.offers[0]?.price ?? 0),
    0,
  );
  const setupStep = step === 0 || step === 1 || step === 3;
  const visibleSteps = step < 7 ? stepKeys.slice(0, 7) : stepKeys;

  function goNext() {
    if (step === 8) setStep(6);
    else if (step < stepKeys.length - 1) setStep((current) => current + 1);
  }

  const deviceNeeds = summarizeNeeds(rooms, devicePlan);
  const requestedDeviceCount = deviceNeeds.reduce((total, need) => total + need.quantity, 0);
  const stageNavigation = {
    onBack: () => setStep((current) => Math.max(0, current - 1)),
    onNext: goNext,
    onJump: setStep,
  };
  return {
    t,
    locale,
    l,
    step,
    setStep,
    property,
    setProperty,
    rooms,
    devicePlan,
    setDevicePlan,
    installationDetails,
    setInstallationDetails,
    updateRooms,
    propertyType,
    installation,
    setInstallation,
    selectedBrands,
    setSelectedBrands,
    selectedCompanies,
    setSelectedCompanies,
    assistance,
    setAssistance,
    budget,
    setBudget,
    deadline,
    setDeadline,
    projectDetails,
    setProjectDetails,
    contact,
    setContact,
    BackIcon,
    NextIcon,
    selectedProducts,
    roomTotal,
    recipients,
    totalArea,
    selectedCost,
    setupStep,
    visibleSteps,
    goNext,
    requestedDeviceCount,
    stageNavigation,
  };
}
export type QuotationWizardModel = ReturnType<typeof useQuotationWizard>;
