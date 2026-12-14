"use client";

import { useState } from "react";
import Image from "@/components/media/DemoImage";
import { useTranslations } from "next-intl";
import {
  Building2,
  ClipboardList,
  FileText,
  Filter,
  Layers,
  MapPin,
  Settings,
  Star,
  Tag,
} from "lucide-react";
import { companyDirectory } from "@/features/companies/data/companies.data";
import styles from "../quotation-selection.module.css";

import { type Shared, Progress, Actions, Heading } from "./StageControls";
const companyArt: Record<string, string> = {
  Aura: "aura",
  "AVATTO Egypt": "avatto",
  Aqara: "aqara",
  SONOFF: "sonoff",
  "Shelly Egypt": "shelly",
};
export function CompanyStage({
  selected,
  onSelect,
  brands,
  location,
  ...nav
}: Shared & {
  selected: string[];
  onSelect: (slug: string) => void;
  brands: string[];
  location: string;
}) {
  const t = useTranslations("Quotation.selection");
  const q = useTranslations("Quotation");
  const l = useTranslations("Quotation.layout");
  const [brandFilter, setBrandFilter] = useState(true);
  const [locationFilter, setLocationFilter] = useState(true);
  const filtered = companyDirectory.filter(
    (c) =>
      (!brandFilter || !brands.length || brands.some((b) => c.brandNames.includes(b))) &&
      (!locationFilter ||
        !location.trim() ||
        c.serviceAreas.some((a) => a.toLowerCase().includes(location.trim().toLowerCase()))),
  );
  const chosen = filtered.find((c) => selected.includes(c.slug));
  return (
    <div className={`${styles.stage} ${styles.company}`}>
      <Heading navy title={l("createTitle")} hint={t("companyHeaderHint")} />
      <Progress
        current={2}
        onJump={nav.onJump}
        items={[
          { label: t("products"), step: 2 },
          { label: q("steps.installation"), step: 3 },
          { label: t("company"), step: 5 },
          { label: t("summary"), step: 6 },
        ]}
      />
      <Heading
        title={t("companyTitle")}
        hint={t("companyHint")}
        pageLabel={t("pageLabel", { number: 17 })}
      />
      <div className={styles.companyLayout}>
        <section className={styles.panel}>
          <h2>{t("suppliers")}</h2>
          <p>{t("suppliersHint")}</p>
          <div className={styles.filterRow}>
            <Filter size={22} />
            {brandFilter && brands.length > 0 && (
              <button type="button" onClick={() => setBrandFilter(false)}>
                {t("products")}: {brands.join(", ")} ×
              </button>
            )}
            {locationFilter && location.trim() && (
              <button type="button" onClick={() => setLocationFilter(false)}>
                {q("steps.installation")}: {location} ×
              </button>
            )}
            <button
              type="button"
              className={styles.clear}
              onClick={() => {
                setBrandFilter(false);
                setLocationFilter(false);
              }}
            >
              {t("clearFilters")}
            </button>
          </div>
          <div className={styles.supplierList}>
            {filtered.map((c) => (
              <label
                className={styles.supplier}
                key={c.slug}
                data-active={selected.includes(c.slug)}
              >
                <span className={styles.supplierLogo}>
                  {companyArt[c.name] ? (
                    <Image
                      src={`/images/demo/${companyArt[c.name]}-fallback.svg`}
                      width={78}
                      height={54}
                      alt=""
                    />
                  ) : (
                    c.initial
                  )}
                </span>
                <span className={styles.supplierText}>
                  <strong>{c.name}</strong>
                  <small>
                    <Layers size={16} />
                    {c.brandNames.join(", ") || q("notSpecified")}
                  </small>
                  <small>
                    <MapPin size={16} />
                    {c.city}
                  </small>
                </span>
                <span className={styles.rating}>
                  <Star size={17} fill="#f6bc19" color="#f6bc19" />
                  {c.rating.toFixed(1)}
                </span>
                <input
                  type="radio"
                  name="supplier"
                  checked={selected.includes(c.slug)}
                  onChange={() => onSelect(c.slug)}
                />
              </label>
            ))}
            {filtered.length === 0 && <p>{t("noSuppliers")}</p>}
          </div>
        </section>
        <aside className={styles.panel}>
          <h2>{t("quotationSummary")}</h2>
          <p>{t("companySummaryHint")}</p>
          <div className={styles.facts}>
            {(
              [
                [Tag, t("brand"), brands.join(", ") || q("anyBrand")],
                [Settings, q("steps.installation"), location || q("notSpecified")],
                [ClipboardList, t("quotationSummary"), l("createTitle")],
                [FileText, t("currentStep"), t("company")],
              ] as const
            ).map(([Icon, label, value], i) => {
              const RowIcon = Icon;
              return (
                <div key={i}>
                  <RowIcon size={21} />
                  <span>{String(label)}</span>
                  <strong>{String(value)}</strong>
                </div>
              );
            })}
          </div>
          <div className={styles.summaryHighlight}>
            <Building2 size={27} />
            <div>
              {t("selectedSupplier")}
              <br />
              <strong>{chosen?.name || q("noneSelected")}</strong>
            </div>
          </div>
        </aside>
      </div>
      <div className={styles.panel}>
        <Actions {...nav} disabled={!chosen} />
      </div>
    </div>
  );
}
