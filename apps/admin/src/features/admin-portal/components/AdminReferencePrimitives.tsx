"use client";
import Image from "next/image";
import { useState, type ReactNode } from "react";
import { Icon, type IconName } from "@souq-smart/ui";
import type { AdminRecord, AdminStatus } from "../types/admin-portal.types";
import type { getAdminCopy } from "../data/admin-portal.data";
import { csvCell } from "../utils/csv";
import s from "../admin-reference.module.css";

export type Section =
  "overview" | "products" | "companies" | "quotations" | "orders" | "payments" | "access";
export type Copy = ReturnType<typeof getAdminCopy>;
export type Translator = (en: string, ar: string) => string;
type Column = { label: string; render: (r: AdminRecord) => ReactNode };
export function Panel({
  children,
  title,
  action,
}: {
  children: ReactNode;
  title?: string;
  action?: ReactNode;
}) {
  return (
    <section className={s.panel}>
      {title && (
        <div className={s.panelTitle}>
          <h2>{title}</h2>
          {action}
        </div>
      )}
      {children}
    </section>
  );
}
export function Button({
  children,
  icon,
  onClick,
  primary = false,
  type = "button",
  disabled = false,
}: {
  children: ReactNode;
  icon?: IconName;
  onClick?: () => void;
  primary?: boolean;
  type?: "button" | "submit";
  disabled?: boolean;
}) {
  return (
    <button
      className={primary ? s.primary : s.button}
      type={type}
      onClick={onClick}
      disabled={disabled}
    >
      {icon && <Icon name={icon} size={15} />}
      {children}
    </button>
  );
}
export function Badge({ status, copy }: { status: AdminStatus; copy: Copy }) {
  const tone = ["active", "approved", "settled", "delivered", "resolved"].includes(status)
    ? "green"
    : ["pending", "revision", "reconciliation"].includes(status)
      ? "amber"
      : ["failed", "disabled", "paused"].includes(status)
        ? "red"
        : "blue";
  return (
    <span className={s.badge} data-tone={tone}>
      {copy.status[status]}
    </span>
  );
}
export function Field({ label, children }: { label: string; children: ReactNode }) {
  return (
    <label className={s.field}>
      <span>{label}</span>
      {children}
    </label>
  );
}
export function Tabs({
  items,
  active,
  onChange,
}: {
  items: string[];
  active: number;
  onChange: (n: number) => void;
}) {
  return (
    <div className={s.tabs} role="group">
      {items.map((item, i) => (
        <button type="button" key={item} aria-pressed={active === i} onClick={() => onChange(i)}>
          {item}
        </button>
      ))}
    </div>
  );
}
export function Metric({
  label,
  value,
  icon,
  tone = "blue",
  note,
}: {
  label: string;
  value: string | number;
  icon: IconName;
  tone?: string;
  note: string;
}) {
  return (
    <div className={s.metric}>
      <span className={s.metricIcon} data-tone={tone}>
        <Icon name={icon} size={23} />
      </span>
      <div>
        <small>{label}</small>
        <strong>{value}</strong>
        <span>{note}</span>
      </div>
    </div>
  );
}

export function exportRecords(records: AdminRecord[]) {
  const csv = [
    "ID,Title,Owner,Date,Status,Value",
    ...records.map((r) =>
      [r.id, r.title, r.owner, r.date, r.status, r.value ?? ""].map(csvCell).join(","),
    ),
  ].join("\n");
  const url = URL.createObjectURL(new Blob([csv], { type: "text/csv;charset=utf-8" }));
  const link = document.createElement("a");
  link.href = url;
  link.download = "souqsmart-preview.csv";
  link.click();
  setTimeout(() => URL.revokeObjectURL(url), 1000);
}
export function Table({
  records,
  columns,
  selected,
  onSelect,
  copy,
  t,
  limit = 8,
  compact = false,
}: {
  records: AdminRecord[];
  columns: Column[];
  selected?: string | null;
  onSelect: (r: AdminRecord) => void;
  copy: Copy;
  t: Translator;
  limit?: number;
  compact?: boolean;
}) {
  const [page, setPage] = useState(0);
  const [size, setSize] = useState(limit);
  const pages = Math.max(1, Math.ceil(records.length / size));
  const index = Math.min(page, pages - 1);
  return (
    <>
      <div className={s.tableScroll}>
        <table className={s.table} data-compact={compact}>
          <thead>
            <tr>
              {columns.map((c) => (
                <th key={c.label}>{c.label}</th>
              ))}
              <th>{copy.common.actions}</th>
            </tr>
          </thead>
          <tbody>
            {records.slice(index * size, (index + 1) * size).map((r) => (
              <tr key={r.id} data-selected={selected === r.id}>
                {columns.map((c) => (
                  <td key={c.label}>{c.render(r)}</td>
                ))}
                <td>
                  <button className={s.rowAction} type="button" onClick={() => onSelect(r)}>
                    <Icon name="eye" size={13} />
                    {t("View", "عرض")}
                  </button>
                </td>
              </tr>
            ))}
          </tbody>
        </table>
        {!records.length && <p className={s.empty}>{copy.common.noResults}</p>}
      </div>
      {!compact && (
        <div className={s.pagination}>
          <span>
            {t("Showing", "عرض")} {records.length ? index * size + 1 : 0}–
            {Math.min(records.length, (index + 1) * size)} {t("of", "من")} {records.length}
          </span>
          <div>
            <button
              aria-label={t("Previous page", "السابق")}
              disabled={!index}
              onClick={() => setPage(index - 1)}
            >
              <Icon name="chevron-left" size={14} />
            </button>
            <strong>{index + 1}</strong>
            <button
              aria-label={t("Next page", "التالي")}
              disabled={index + 1 >= pages}
              onClick={() => setPage(index + 1)}
            >
              <Icon name="chevron-right" size={14} />
            </button>
          </div>
          <select
            aria-label={t("Rows per page", "عدد الصفوف")}
            value={size}
            onChange={(e) => {
              setSize(Number(e.target.value));
              setPage(0);
            }}
          >
            {[5, 8, 10, 20].map((n) => (
              <option key={n} value={n}>
                {n} / {t("page", "صفحة")}
              </option>
            ))}
          </select>
        </div>
      )}
    </>
  );
}
const logoNames = ["hazer", "aster", "delta", "avatto", "aqara", "sonoff", "homelink", "shelly"];
export function Logo({ name }: { name: string }) {
  const logo = logoNames.find((n) => name.toLowerCase().includes(n));
  return logo ? (
    <Image
      className={s.logo}
      src={"/images/reference/" + logo + ".webp"}
      alt=""
      width={64}
      height={64}
      unoptimized
    />
  ) : (
    <span className={s.fallbackLogo}>
      <Icon name="building-2" size={20} />
    </span>
  );
}
export function ProductImage({ name }: { name: string }) {
  const image = /camera|كاميرا/i.test(name)
    ? "camera"
    : /hub|مركز/i.test(name)
      ? "hubs"
      : /sensor|مستشعر/i.test(name)
        ? "sensors"
        : /bulb|مصباح/i.test(name)
          ? "bulb"
          : /switch|مفتاح/i.test(name)
            ? "switch"
            : null;
  return image ? (
    <Image
      className={s.productImage}
      src={"/images/reference/" + image + ".webp"}
      alt=""
      width={64}
      height={64}
      unoptimized
    />
  ) : (
    <span className={s.fallbackLogo}>
      <Icon name="package" size={20} />
    </span>
  );
}
function RecordName({ record, kind }: { record: AdminRecord; kind: Section }) {
  return (
    <div className={s.recordName}>
      {kind === "products" ? (
        <ProductImage name={record.title} />
      ) : kind === "companies" || kind === "orders" ? (
        <Logo name={record.owner} />
      ) : null}
      <span>
        <strong>{record.title}</strong>
        <small>{record.subtitle}</small>
      </span>
    </div>
  );
}
export function columnsFor(section: Section, t: Translator, copy: Copy): Column[] {
  const ref = {
    label: t("Reference", "المرجع"),
    render: (r: AdminRecord) => <strong className={s.reference}>{r.id}</strong>,
  };
  const name = (label: string) => ({
    label,
    render: (r: AdminRecord) => <RecordName record={r} kind={section} />,
  });
  const owner = { label: t("Company", "الشركة"), render: (r: AdminRecord) => r.owner };
  const date = { label: t("Updated", "التحديث"), render: (r: AdminRecord) => r.date };
  const status = {
    label: t("Status", "الحالة"),
    render: (r: AdminRecord) => <Badge status={r.status} copy={copy} />,
  };
  const value = (label: string) => ({
    label,
    render: (r: AdminRecord) => <strong>{r.value ?? "—"}</strong>,
  });
  if (section === "products")
    return [
      { ...ref, label: t("SKU / ID", "الرمز") },
      name(t("Product", "المنتج")),
      owner,
      value(t("Variants", "الأنواع")),
      status,
      date,
    ];
  if (section === "companies")
    return [name(t("Company", "الشركة")), value(t("Verification", "التحقق")), status, date];
  if (section === "orders")
    return [
      { ...ref, label: t("Order ID", "رقم الطلب") },
      {
        ...owner,
        render: (r: AdminRecord) => (
          <div className={s.recordName}>
            <Logo name={r.owner} />
            <span>{r.owner}</span>
          </div>
        ),
      },
      date,
      value(t("Amount", "المبلغ")),
      status,
    ];
  if (section === "payments")
    return [
      ref,
      name(t("Transaction", "المعاملة")),
      owner,
      value(t("Amount", "المبلغ")),
      status,
      date,
    ];
  if (section === "quotations")
    return [
      ref,
      name(t("Customer / Property", "العميل / العقار")),
      date,
      owner,
      value(t("Brand", "العلامة")),
      status,
    ];
  return [name(t("Account", "الحساب")), owner, value(t("Access", "الوصول")), status];
}
