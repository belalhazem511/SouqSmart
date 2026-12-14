"use client";
import type { ReactNode } from "react";
import { Icon } from "./icon";
import { recordOwner, type PortalRecord } from "./records";
type Classes = Record<string, string>;
type Labels = {
  reference: string;
  item: string;
  date?: string;
  updated?: string;
  status: string;
  owner?: string;
  customer?: string;
  value: string;
  actions: string;
  noResults: string;
};
export function PortalHeading({
  styles,
  copy,
  page,
}: {
  styles: Classes;
  copy: { workspace: string; preview: string };
  page: { title: string; description: string };
}) {
  return (
    <div className={styles.pageHeading}>
      <div>
        <span className={styles.eyebrow}>{copy.workspace}</span>
        <h1>{page.title}</h1>
        <p>{page.description}</p>
      </div>
      <span className={styles.previewPill}>
        <Icon name="eye" size={14} />
        {copy.preview}
      </span>
    </div>
  );
}
export function RecordFilters({
  styles,
  tableQuery,
  setTableQuery,
  statusFilter,
  setStatusFilter,
  statusOptions,
  copy,
  isRtl,
  onReset,
  children,
}: {
  styles: Classes;
  tableQuery: string;
  setTableQuery: (value: string) => void;
  statusFilter: string;
  setStatusFilter: (value: string) => void;
  statusOptions: string[];
  copy: { common: { search: string; allStatuses: string }; status: Record<string, string> };
  isRtl: boolean;
  onReset: () => void;
  children?: ReactNode;
}) {
  return (
    <div className={styles.tableToolbar}>
      <label className={styles.tableSearch}>
        <Icon name="search" size={16} />
        <input
          value={tableQuery}
          onChange={(event) => setTableQuery(event.target.value)}
          placeholder={copy.common.search}
          aria-label={copy.common.search}
        />
      </label>
      <label className={styles.statusFilter}>
        <Icon name="filter" size={15} />
        <select
          aria-label={copy.common.allStatuses}
          value={statusFilter}
          onChange={(event) => setStatusFilter(event.target.value)}
        >
          <option value="all">{copy.common.allStatuses}</option>
          {statusOptions.map((status) => (
            <option key={status} value={status}>
              {copy.status[status]}
            </option>
          ))}
        </select>
        <Icon name="chevron-down" size={14} />
      </label>
      <button
        className={styles.outlineButton}
        type="button"
        onClick={() => {
          setStatusFilter("all");
          setTableQuery("");
          onReset();
        }}
      >
        {isRtl ? "إعادة ضبط" : "Reset"}
      </button>
      {children}
    </div>
  );
}
export function RecordsTable<T extends PortalRecord>({
  styles,
  locale,
  copy,
  records,
  onSelect,
}: {
  styles: Classes;
  locale: string;
  copy: { common: Labels; status: Record<string, string> };
  records: T[];
  onSelect?: (record: T) => void;
}) {
  const isRtl = locale === "ar";
  if (records.length === 0)
    return (
      <div className={styles.emptyState}>
        <span>
          <Icon name="search" size={22} />
        </span>
        <strong>{copy.common.noResults}</strong>
      </div>
    );
  return (
    <div className={styles.tableScroll}>
      <table className={styles.dataTable}>
        <thead>
          <tr>
            <th>{copy.common.reference}</th>
            <th>{copy.common.item}</th>
            <th>{copy.common.customer ?? copy.common.owner}</th>
            <th>{copy.common.date ?? copy.common.updated}</th>
            <th>{copy.common.status}</th>
            <th>{copy.common.value}</th>
            {onSelect && <th>{copy.common.actions}</th>}
          </tr>
        </thead>
        <tbody>
          {records.map((record) => (
            <tr key={record.id}>
              <td>
                <span className={styles.referenceCell}>{record.id}</span>
              </td>
              <td>
                <div className={styles.recordCell}>
                  <span className={styles.recordGlyph}>
                    <Icon name="file-text" size={17} />
                  </span>
                  <span>
                    <strong>{record.title}</strong>
                    <small>{record.subtitle}</small>
                  </span>
                </div>
              </td>
              <td className={styles.ownerCell}>{recordOwner(record)}</td>
              <td className={styles.dateCell}>{record.date}</td>
              <td>
                <span className={styles.statusPill + " " + styles["status_" + record.status]}>
                  {copy.status[record.status]}
                </span>
              </td>
              <td className={styles.valueCell}>{record.value ?? "—"}</td>
              {onSelect && (
                <td>
                  <button
                    className={styles.rowAction}
                    type="button"
                    onClick={() => onSelect(record)}
                  >
                    <Icon name="eye" size={15} />
                    {isRtl ? "عرض" : "View"}
                  </button>
                </td>
              )}
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  );
}
