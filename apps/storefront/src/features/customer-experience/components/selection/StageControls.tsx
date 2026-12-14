"use client";

import { useLocale, useTranslations } from "next-intl";
import { ArrowLeft, ArrowRight, Check, ChevronRight, FileText, Minus, Plus } from "lucide-react";
import styles from "../quotation-selection.module.css";

export type Shared = { onBack: () => void; onNext: () => void; onJump: (step: number) => void };
export function Progress({
  items,
  current,
  onJump,
}: {
  items: { label: string; step: number }[];
  current: number;
  onJump: (step: number) => void;
}) {
  const t = useTranslations("Quotation");
  return (
    <nav className={styles.progress} aria-label={t("progressLabel")}>
      {items.map((item, index) => (
        <button
          key={item.step}
          type="button"
          data-active={index === current}
          data-done={index < current}
          aria-current={index === current ? "step" : undefined}
          onClick={() => onJump(item.step)}
        >
          <span>{index < current ? <Check size={18} /> : index + 1}</span>
          <strong>{item.label}</strong>
        </button>
      ))}
    </nav>
  );
}
export function Actions({
  onBack,
  onNext,
  disabled = false,
}: Pick<Shared, "onBack" | "onNext"> & { disabled?: boolean }) {
  const t = useTranslations("Quotation");
  const l = useTranslations("Quotation.layout");
  const ar = useLocale() === "ar";
  const Back = ar ? ArrowRight : ArrowLeft;
  const Next = ar ? ArrowLeft : ArrowRight;
  return (
    <div className={styles.actions}>
      <button type="button" onClick={onBack}>
        <Back size={17} />
        {t("back")}
      </button>
      <button type="button" className={styles.primary} disabled={disabled} onClick={onNext}>
        {l("next")}
        <Next size={17} />
      </button>
    </div>
  );
}
export function Heading({
  title,
  hint,
  navy = false,
  pageLabel,
}: {
  title: string;
  hint: string;
  navy?: boolean;
  pageLabel?: string;
}) {
  return (
    <header className={`${styles.heading} ${navy ? styles.navy : ""}`}>
      {navy && <FileText size={43} />}
      <div>
        <h1>{title}</h1>
        <p>{hint}</p>
      </div>
      {pageLabel && <span className={styles.pageLabel}>{pageLabel}</span>}
    </header>
  );
}
export function Breadcrumb() {
  const l = useTranslations("Quotation.layout");
  return (
    <div className={styles.breadcrumb}>
      <span>{l("home")}</span>
      <ChevronRight size={15} />
      {l("createTitle")}
    </div>
  );
}
export function Counter({
  value,
  onChange,
  label,
}: {
  value: number;
  onChange: (n: number) => void;
  label: string;
}) {
  return (
    <div className={styles.counter}>
      <button
        type="button"
        aria-label={`${label} −`}
        disabled={value === 0}
        onClick={() => onChange(Math.max(0, value - 1))}
      >
        <Minus size={17} />
      </button>
      <output aria-live="polite">{value}</output>
      <button
        type="button"
        aria-label={`${label} +`}
        disabled={value >= 999}
        onClick={() => onChange(Math.min(999, value + 1))}
      >
        <Plus size={17} />
      </button>
    </div>
  );
}
