"use client";

import type { AdminStatus } from "../types/admin-portal.types";
import { AdminOperationsActions } from "./AdminOperationsActions";
import styles from "../admin-portal.module.css";

import type { AdminSectionContentProps } from "../types/section-props";

import { Icon, PortalHeading, RecordFilters, RecordsTable } from "@souq-smart/ui";
import { useAdminRecords } from "./useAdminRecords";

function StatusPill({ status, label }: { status: AdminStatus; label: string }) {
  return <span className={`${styles.statusPill} ${styles[`status_${status}`]}`}>{label}</span>;
}

export function AdminRecords(props: AdminSectionContentProps) {
  const model = useAdminRecords(props);
  const {
    filteredRecords,
    section,
    locale,
    copy,
    isRtl,
    page,

    setRecords,
    statusFilter,
    setStatusFilter,
    tableQuery,
    setTableQuery,
    setSelectedId,
    toast,
    setToast,
    selectedRecord,
    statusOptions,
  } = model;
  return (
    <div
      className={styles.sectionPage}
      data-workspace-section={section}
      data-detail-open={!!selectedRecord}
    >
      <PortalHeading styles={styles} copy={copy} page={page} />
      <section className={styles.panel + " " + styles.tablePanel}>
        <div className={styles.panelHeading}>
          <div>
            <h2>{page.title}</h2>
            <p>
              {isRtl
                ? "استخدم البحث وتصفية الحالة لمراجعة السجلات"
                : "Search and filter the records to review operational items"}
            </p>
          </div>
          <span className={styles.countPill}>
            {filteredRecords.length} {copy.common.records}
          </span>
        </div>
        <RecordFilters
          styles={styles}
          tableQuery={tableQuery}
          setTableQuery={setTableQuery}
          statusFilter={statusFilter}
          setStatusFilter={setStatusFilter}
          statusOptions={statusOptions}
          copy={copy}
          isRtl={isRtl}
          onReset={() => setSelectedId(null)}
        />
        <RecordsTable
          styles={styles}
          records={filteredRecords}
          locale={locale}
          copy={copy}
          onSelect={(row) => setSelectedId(row.id)}
        />
        <div className={styles.tableFooter}>
          <span>
            {copy.common.showing} {filteredRecords.length} {copy.common.records}
          </span>
          <span>{isRtl ? "بيانات تجريبية" : "Sample records"}</span>
        </div>
      </section>
      {selectedRecord && (
        <section className={styles.detailPanel}>
          <div className={styles.detailTop}>
            <div>
              <span className={styles.eyebrow}>
                {copy.common.details} · {selectedRecord.id}
              </span>
              <h2>{selectedRecord.title}</h2>
              <p>{selectedRecord.subtitle}</p>
            </div>
            <button
              className={styles.iconButtonLight}
              type="button"
              onClick={() => setSelectedId(null)}
              aria-label={copy.common.close}
            >
              <Icon name="x" size={18} />
            </button>
          </div>
          <div className={styles.detailFacts}>
            <div>
              <small>{copy.common.owner}</small>
              <strong>{selectedRecord.owner}</strong>
            </div>
            <div>
              <small>{copy.common.updated}</small>
              <strong>{selectedRecord.date}</strong>
            </div>
            <div>
              <small>{copy.common.status}</small>
              <StatusPill
                status={selectedRecord.status}
                label={copy.status[selectedRecord.status]}
              />
            </div>
            <div>
              <small>{copy.common.value}</small>
              <strong>{selectedRecord.value ?? "—"}</strong>
            </div>
          </div>
          {["shipments", "returns", "orders", "support", "refunds"].includes(section) && (
            <AdminOperationsActions
              key={selectedRecord.id}
              section={section}
              status={selectedRecord.status}
              notes={selectedRecord.notes ?? []}
              ar={isRtl}
              onApply={(status, note) => {
                setRecords((current) =>
                  current.map((record) =>
                    record.id === selectedRecord.id
                      ? { ...record, status, notes: [...(record.notes ?? []), note] }
                      : record,
                  ),
                );
                setToast(isRtl ? "تم حفظ الإجراء في المعاينة فقط" : "Action saved in preview only");
              }}
            />
          )}
        </section>
      )}
      {toast && (
        <div className={styles.toast} role="status">
          <Icon name="check-circle" size={16} />
          {toast}
          <button type="button" onClick={() => setToast("")} aria-label={copy.common.close}>
            <Icon name="x" size={14} />
          </button>
        </div>
      )}
      <section className={styles.noticeBar}>
        <Icon name="info" size={19} />
        <div>
          <strong>{copy.common.preview}</strong>
          <p>{copy.common.sampleNotice}</p>
        </div>
      </section>
    </div>
  );
}
