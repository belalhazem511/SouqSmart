"use client";

import { useState } from "react";
import {
  ArrowLeft,
  ArrowRight,
  BedDouble,
  Building2,
  ChevronRight,
  Home,
  Info,
  Layers,
  MapPin,
  ShieldCheck,
  Star,
  UserRound,
} from "lucide-react";
import { useLocale, useTranslations } from "next-intl";
import { Link } from "@/i18n/navigation";
import { companyDirectory } from "@/features/companies/data/companies.data";
import type { PropertySetup, RoomEntry, InstallationSetup } from "./QuotationSetupSteps";
import { summarizeNeeds, type DevicePlan } from "./QuotationSelectionStages";
import { QuoteFacts, QuotePanel } from "./QuotationPanels";
import {
  validEmail,
  validPhone,
  validText,
  validRooms,
  validOptionalArea,
} from "../utils/preview-validation";
import s from "./quotation-records.module.css";
export type ReviewContact = { name: string; phone: string; email: string; method: string };
type Props = {
  property: PropertySetup;
  rooms: RoomEntry[];
  plan: DevicePlan;
  brands: string[];
  companies: string[];
  installation: string;
  installationDetails: InstallationSetup;
  contact: ReviewContact;
  extraProducts: string[];
  optionalNotes: string[];
  onContact: (value: ReviewContact) => void;
  onBack: () => void;
  onJump: (step: number) => void;
};
export function QuotationReviewStage({
  property,
  rooms,
  plan,
  brands,
  companies,
  installation,
  installationDetails,
  contact,
  extraProducts,
  optionalNotes,
  onContact,
  onBack,
  onJump,
}: Props) {
  const t = useTranslations("Quotation");
  const l = useTranslations("Quotation.layout");
  const x = useTranslations("Quotation.final");
  const d = useTranslations("Quotation.selection");
  const ar = useLocale() === "ar";
  const Back = ar ? ArrowRight : ArrowLeft;
  const Next = ar ? ArrowLeft : ArrowRight;
  const [editing, setEditing] = useState(false);
  const [consent, setConsent] = useState(false);
  const [prepared, setPrepared] = useState(false);
  const company = companyDirectory.find((item) => companies.includes(item.slug));
  const validContact =
    validText(contact.name, 120) && validPhone(contact.phone) && validEmail(contact.email);
  const validProject = validRooms(rooms) && validOptionalArea(property.size);
  const valid = !!company && validContact && validProject;
  const stages = [
    { label: t("steps.property"), step: 0 },
    { label: t("steps.rooms"), step: 1 },
    { label: x("requirements"), step: 2 },
    { label: x("selectBrand"), step: 4 },
    { label: x("selectCompany"), step: 5 },
    { label: x("contact"), step: 6 },
    { label: x("review"), step: 6 },
  ];
  const contactFields = [
    ["name", x("name")],
    ["phone", x("phone")],
    ["email", x("email")],
  ] as const;
  return (
    <div className={`${s.screen} ${s.review}`}>
      <nav className={s.breadcrumb}>
        <Link href="/">{l("home")}</Link>
        <ChevronRight size={14} />
        <Link href="/account/quotations">{x("myQuotations")}</Link>
        <ChevronRight size={14} />
        <span>{x("quotation7")}</span>
        <ChevronRight size={14} />
        <span>{x("review")}</span>
      </nav>
      <header className={s.heading}>
        <div>
          <h1>
            {x("quotation7")} – <span>{x("review")}</span>
          </h1>
          <p>{x("reviewHint")}</p>
        </div>
      </header>
      <nav className={s.progress} aria-label={t("progressLabel")}>
        {stages.map((item, index) => (
          <button
            key={index}
            type="button"
            aria-current={index === 6 ? "step" : undefined}
            onClick={() => {
              if (index === 5) {
                setPrepared(false);
                setEditing(true);
              } else onJump(item.step);
            }}
          >
            <span>{index + 1}</span>
            <strong>{item.label}</strong>
          </button>
        ))}
      </nav>
      <div className={s.columns}>
        <div className={s.stack}>
          <QuotePanel
            title={x("propertyDetails")}
            icon={Home}
            action={x("edit")}
            onEdit={() => onJump(0)}
          >
            <QuoteFacts
              items={[
                { label: x("propertyType"), value: t(`propertyTypes.${property.type}`) },
                { label: x("location"), value: property.location || t("notSpecified") },
                {
                  label: x("area"),
                  value: property.size ? property.size + " m²" : t("notSpecified"),
                },
                { label: l("finishing"), value: l(`finishOptions.${property.finishing}.title`) },
              ]}
            />
          </QuotePanel>
          <QuotePanel
            title={x("roomRequirements")}
            icon={BedDouble}
            action={x("edit")}
            onEdit={() => onJump(2)}
          >
            <div className={s.tableWrap}>
              <table className={s.table}>
                <thead>
                  <tr>
                    <th>{x("room")}</th>
                    <th>{x("requirements")}</th>
                  </tr>
                </thead>
                <tbody>
                  {rooms.map((room) => {
                    const needs = summarizeNeeds([{ ...room, quantity: 1 }], plan).filter(
                      (need) => need.quantity || need.unsure,
                    );
                    return (
                      <tr key={room.id}>
                        <td>
                          <span className={s.roomName}>
                            <BedDouble size={18} />
                            {room.name}
                            {room.quantity > 1 ? ` (×${room.quantity})` : ""}
                          </span>
                        </td>
                        <td>
                          {needs
                            .map(
                              (need) =>
                                `${d(`kind.${need.kind}.title`)} × ${need.quantity}${need.unsure ? ` (${d("notSure")})` : ""}`,
                            )
                            .concat(room.notes ? [room.notes] : [])
                            .join(", ") || t("noneSelected")}
                        </td>
                      </tr>
                    );
                  })}
                </tbody>
              </table>
            </div>
            <p>
              {t(`installationOptions.${installation}.title`)} · {l("neutral")}:{" "}
              {l(installationDetails.neutral)}
              {installationDetails.notes ? ` · ${installationDetails.notes}` : ""}
            </p>
            {extraProducts.length > 0 && (
              <p>
                {x("productSelection")}: {extraProducts.join(", ")}
              </p>
            )}
            {optionalNotes.length > 0 && <p>{optionalNotes.join(" · ")}</p>}
          </QuotePanel>
          <QuotePanel
            title={x("preferredBrand")}
            icon={Layers}
            action={x("edit")}
            onEdit={() => onJump(4)}
          >
            <div className={s.brandLine}>
              <div className={s.logoTile}>{brands.join(", ") || "—"}</div>
              <div>
                <p>{x("selectedBrand")}</p>
                <h3>{brands.join(", ") || t("anyBrand")}</h3>
                <p>{x("brandHint")}</p>
              </div>
            </div>
          </QuotePanel>
        </div>
        <div className={s.stack}>
          <QuotePanel
            title={x("selectedCompany")}
            icon={Building2}
            action={x("edit")}
            onEdit={() => onJump(5)}
          >
            <div className={s.companyLine}>
              <div className={s.logoTile}>{company?.name || "—"}</div>
              <div>
                <h3>{company?.name || t("noneSelected")}</h3>
                <p>{x("supplier")}</p>
                {company && (
                  <>
                    <span className={s.inlineMeta}>
                      <MapPin size={14} />
                      {company.city}
                    </span>
                    <span className={s.inlineMeta}>
                      <Star size={16} fill="#f4b520" color="#f4b520" />
                      {company.rating.toFixed(1)}
                    </span>
                  </>
                )}
              </div>
            </div>
          </QuotePanel>
          <QuotePanel
            title={x("contactInfo")}
            icon={UserRound}
            action={editing ? x("done") : x("edit")}
            onEdit={() => {
              setPrepared(false);
              setEditing(!editing);
            }}
          >
            <div className={s.contactGrid}>
              {contactFields.map(([key, label]) =>
                editing ? (
                  <label key={key}>
                    {label}
                    <input
                      type={key === "email" ? "email" : key === "phone" ? "tel" : "text"}
                      maxLength={key === "email" ? 254 : key === "phone" ? 40 : 120}
                      value={contact[key]}
                      onChange={(e) => {
                        onContact({ ...contact, [key]: e.target.value });
                        setPrepared(false);
                      }}
                    />
                  </label>
                ) : (
                  <div key={key}>
                    <span>{label}</span>
                    <strong>{contact[key] || "—"}</strong>
                  </div>
                ),
              )}
              {editing ? (
                <label>
                  {x("preferredContact")}
                  <select
                    value={contact.method}
                    onChange={(e) => {
                      onContact({ ...contact, method: e.target.value });
                      setPrepared(false);
                    }}
                  >
                    <option value="phone">{x("phone")}</option>
                    <option value="email">{x("email")}</option>
                    <option value="both">{x("both")}</option>
                  </select>
                </label>
              ) : (
                <div>
                  <span>{x("preferredContact")}</span>
                  <strong>
                    {x(
                      contact.method === "email"
                        ? "email"
                        : contact.method === "both"
                          ? "both"
                          : "phone",
                    )}
                  </strong>
                </div>
              )}
            </div>
            {editing && (
              <button type="button" className={s.outline} onClick={() => onJump(7)}>
                {t("stepTitles.requestDetails")}
              </button>
            )}
          </QuotePanel>
          <QuotePanel title={x("consentTitle")} icon={ShieldCheck}>
            <label className={s.consent}>
              <input
                type="checkbox"
                checked={consent}
                onChange={(e) => {
                  setConsent(e.target.checked);
                  setPrepared(false);
                }}
              />
              <span>{x("consent", { company: company?.name || x("supplier") })}</span>
            </label>
            <div className={s.hint}>
              <Info size={19} />
              <p>{x("privacy", { company: company?.name || x("supplier") })}</p>
            </div>
          </QuotePanel>
        </div>
      </div>
      <footer className={s.actions}>
        <button className={s.outline} type="button" onClick={onBack}>
          <Back size={17} />
          {t("back")}
        </button>
        <div className={s.actionsEnd}>
          <button
            className={s.primary}
            type="button"
            disabled={!consent || !valid || prepared}
            onClick={() => {
              setEditing(false);
              setPrepared(true);
            }}
          >
            {x("submit")}
            <Next size={17} />
          </button>
          <p>{x("previewOnly")}</p>
          {!validContact && <p>{x("completeContact")}</p>}
          {!validProject && <p>{x("invalidProject")}</p>}
        </div>
      </footer>
      {prepared && (
        <div role="status" className={s.success}>
          {x("prepared")}{" "}
          <button className={s.outline} type="button" onClick={() => window.print()}>
            {x("print")}
          </button>
        </div>
      )}
    </div>
  );
}
