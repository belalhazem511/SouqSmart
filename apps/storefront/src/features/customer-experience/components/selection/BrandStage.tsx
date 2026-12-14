"use client";

import Image from "@/components/media/DemoImage";
import { useLocale, useTranslations } from "next-intl";
import {
  FileText,
  Info,
  Layers,
  Network,
  ShieldCheck,
  Sparkles,
  Tag,
  Wallet,
  Wifi,
} from "lucide-react";
import { brandDirectory } from "@/features/companies/data/companies.data";
import type { RoomEntry, PropertySetup } from "../QuotationSetupSteps";
import { formatPrice } from "../../utils/format-price";
import styles from "../quotation-selection.module.css";

import { type Shared, Progress, Actions, Heading, Breadcrumb } from "./StageControls";
import { type DevicePlan, summarizeNeeds } from "./devicePlan";
const preferred = ["AVATTO", "Aqara", "SONOFF"];
const brandArt: Record<string, string> = { AVATTO: "avatto", Aqara: "aqara", SONOFF: "sonoff" };
export function BrandStage({
  selected,
  onSelect,
  budget,
  onBudget,
  property,
  rooms,
  plan,
  ...nav
}: Shared & {
  selected: string[];
  onSelect: (v: string[]) => void;
  budget: string;
  onBudget: (v: string) => void;
  property: PropertySetup;
  rooms: RoomEntry[];
  plan: DevicePlan;
}) {
  const t = useTranslations("Quotation.selection");
  const q = useTranslations("Quotation");
  const l = useTranslations("Quotation.layout");
  const locale = useLocale();
  const brands = preferred
    .map((name) => brandDirectory.find((b) => b.name === name))
    .filter((b) => b !== undefined);
  const needs = summarizeNeeds(rooms, plan).filter((r) => r.quantity || r.unsure);
  const options = ["10000", "15000", "20000", "30000", "50000", "75000", "100000"];
  return (
    <div className={`${styles.stage} ${styles.brand}`}>
      <Breadcrumb />
      <Heading
        title={l("createTitle")}
        hint={l("createDescription")}
        pageLabel={t("pageOf", { number: 16, total: 16 })}
      />
      <Progress
        current={4}
        onJump={nav.onJump}
        items={[
          { label: t("homeDetails"), step: 0 },
          { label: t("needs"), step: 2 },
          { label: q("steps.rooms"), step: 1 },
          { label: t("products"), step: 3 },
          { label: t("brand"), step: 4 },
          { label: t("reviewSubmit"), step: 6 },
        ]}
      />
      <div className={styles.brandLayout}>
        <section className={styles.panel}>
          <div className={styles.panelHeading}>
            <Tag size={28} />
            <div>
              <h2>{t("chooseBrand")}</h2>
              <p>{t("chooseBrandHint")}</p>
            </div>
          </div>
          <div className={styles.brandCards}>
            {brands.map((b) => (
              <label
                key={b.slug}
                className={styles.brandCard}
                data-active={selected.includes(b.name)}
              >
                <input
                  type="radio"
                  name="preferred-brand"
                  checked={selected.includes(b.name)}
                  onChange={() => onSelect([b.name])}
                />
                <Image
                  src={`/images/home/reference/${brandArt[b.name]}.webp`}
                  width={130}
                  height={44}
                  alt={b.name}
                />
                <p>{t(`brandCopy.${brandArt[b.name]}.description`)}</p>
                <ul>
                  {[Wifi, Network, ShieldCheck].map((Icon, index) => (
                    <li key={index}>
                      <Icon size={17} />
                      {t(`brandCopy.${brandArt[b.name]}.feature${index + 1}`)}
                    </li>
                  ))}
                </ul>
              </label>
            ))}
          </div>
          <label className={styles.helpChoice} data-active={selected.length === 0}>
            <Sparkles size={30} />
            <span>
              <strong>{t("helpChoose")}</strong>
              <small>{t("helpChooseHint")}</small>
            </span>
            <input
              type="radio"
              name="preferred-brand"
              checked={selected.length === 0}
              onChange={() => onSelect([])}
            />
          </label>
          <div className={styles.panelHeading}>
            <Wallet size={28} />
            <div>
              <h2>{t("optionalBudget")}</h2>
              <p>{t("budgetHint")}</p>
            </div>
          </div>
          <div className={styles.budgetRow}>
            <label className={styles.budgetInput}>
              <span>EGP</span>
              <select
                aria-label={t("optionalBudget")}
                value={budget}
                onChange={(e) => onBudget(e.target.value)}
              >
                <option value="">{q("notSpecified")}</option>
                {budget && !options.includes(budget) && <option value={budget}>{budget}</option>}
                {options.map((v) => (
                  <option key={v} value={v}>
                    {Number(v).toLocaleString(locale)}
                  </option>
                ))}
              </select>
            </label>
            <div className={styles.info}>
              <Info size={16} />
              {t("budgetNote")}
            </div>
          </div>
          <Actions {...nav} />
        </section>
        <aside className={styles.panel}>
          <div className={styles.panelHeading}>
            <FileText size={28} />
            <div>
              <h2>{t("quotationSummary")}</h2>
              <p>{t("selectionsSoFar")}</p>
            </div>
          </div>
          <div className={styles.facts}>
            {[
              [t("homeDetails"), q(`propertyTypes.${property.type}`)],
              [l("size"), property.size ? `${property.size} m²` : q("notSpecified")],
              [q("steps.rooms"), String(rooms.reduce((n, r) => n + r.quantity, 0))],
              [
                t("products"),
                needs.map((r) => t(`kind.${r.kind}.title`)).join(", ") || q("noneSelected"),
              ],
              [t("brand"), selected.join(", ") || q("anyBrand")],
            ].map(([label, value]) => (
              <div key={label}>
                <Layers size={20} />
                <span>{label}</span>
                <strong>{value}</strong>
              </div>
            ))}
          </div>
          <div className={styles.summaryHighlight}>
            <Wallet size={22} />
            <strong>{t("optionalBudget")}</strong>
            <b>
              {budget && Number.isFinite(Number(budget))
                ? formatPrice(Number(budget), locale)
                : q("notSpecified")}
            </b>
          </div>
        </aside>
      </div>
    </div>
  );
}
