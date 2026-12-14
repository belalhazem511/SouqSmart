"use client";

import Image from "@/components/media/DemoImage";
import { MapPin } from "lucide-react";
import { useTranslations } from "next-intl";
import styles from "../quotation-setup.module.css";

import { FieldTitle, type PropertySetup } from "./fields";
export function PropertyStep({
  value,
  onChange,
}: {
  value: PropertySetup;
  onChange: (value: PropertySetup) => void;
}) {
  const t = useTranslations("Quotation");
  const l = useTranslations("Quotation.layout");
  const patch = (change: Partial<PropertySetup>) => onChange({ ...value, ...change });
  return (
    <div className={styles.propertyContent}>
      <FieldTitle title={l("propertyHeading")} hint={l("propertyHint")} />
      <div className={styles.propertyCards}>
        {(["apartment", "villa", "office"] as const).map((type) => (
          <label key={type} className={styles.propertyCard} data-selected={value.type === type}>
            <Image src={`/images/quotation/${type}.webp`} alt="" width={132} height={94} />
            <span>
              <strong>{t(`propertyTypes.${type}`)}</strong>
              <small>{l(`propertyDesc.${type}`)}</small>
            </span>
            <input
              type="radio"
              name="propertyType"
              checked={value.type === type}
              onChange={() => patch({ type })}
            />
          </label>
        ))}
      </div>
      <div className={styles.twoColumns}>
        <label className={styles.field}>
          <FieldTitle title={l("areaHeading")} hint={l("areaHint")} />
          <span className={styles.inputGroup}>
            <MapPin size={18} />
            <input
              value={value.location}
              maxLength={200}
              onChange={(e) => patch({ location: e.target.value })}
              placeholder={t("cityPlaceholder")}
            />
          </span>
        </label>
        <label className={styles.field}>
          <FieldTitle title={l("size")} hint={l("sizeHint")} />
          <span className={styles.inputGroup}>
            <input
              type="number"
              min={0}
              max={100000}
              value={value.size}
              onChange={(e) => patch({ size: e.target.value })}
            />
            <span className={styles.unit}>m²</span>
          </span>
        </label>
      </div>
      <FieldTitle title={l("finishing")} hint={l("finishingHint")} />
      <div className={styles.finishCards}>
        {(["full", "semi", "shell"] as const).map((finishing) => (
          <label
            className={styles.option}
            key={finishing}
            data-selected={value.finishing === finishing}
          >
            <input
              type="radio"
              name="finishing"
              checked={value.finishing === finishing}
              onChange={() => patch({ finishing })}
            />
            <span>
              <strong>{l(`finishOptions.${finishing}.title`)}</strong>
              <small>{l(`finishOptions.${finishing}.description`)}</small>
            </span>
          </label>
        ))}
      </div>
    </div>
  );
}
