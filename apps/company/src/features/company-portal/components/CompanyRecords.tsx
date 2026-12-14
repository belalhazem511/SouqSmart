"use client";

import styles from "../company-portal.module.css";

import type { CompanySectionContentProps } from "../types/section-props";

import { Icon, PortalHeading, RecordFilters, RecordsTable } from "@souq-smart/ui";
import { Toast } from "./CompanyFeedback";
import { useCompanyRecords } from "./useCompanyRecords";
import { CreateRecordForm } from "./CreateRecordForm";
import { CompanyRecordDetails } from "./CompanyRecordDetails";
export function CompanyRecords(props: CompanySectionContentProps) {
  const model = useCompanyRecords(props);
  const {
    filteredRecords,

    locale,
    copy,
    isRtl,
    page,

    statusFilter,
    setStatusFilter,
    tableQuery,
    setTableQuery,
    setSelectedId,
    toast,
    setToast,
    setCreateOpen,
    statusOptions,
    selectRecord,
    createLabel,
    canCreate,
  } = model;
  return (
    <div className={styles.sectionPage}>
      <PortalHeading styles={styles} copy={copy} page={page} />
      <section className={`${styles.panel} ${styles.tablePanel}`}>
        <div className={styles.panelHeading}>
          <div>
            <h2>{page.title}</h2>
            <p>
              {isRtl
                ? "استخدم البحث وتصفية الحالة لمراجعة السجلات"
                : "Search and filter your records to review current activity"}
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
        >
          {canCreate && (
            <button
              className={styles.primaryButton}
              type="button"
              onClick={() => setCreateOpen((open) => !open)}
            >
              <Icon name="plus" size={15} />
              {createLabel}
            </button>
          )}
        </RecordFilters>
        <CreateRecordForm model={model} />
        <RecordsTable
          styles={styles}
          records={filteredRecords}
          locale={locale}
          copy={copy}
          onSelect={selectRecord}
        />
        <div className={styles.tableFooter}>
          <span>
            {copy.common.showing} {filteredRecords.length} {copy.common.records}
          </span>
          <span>{isRtl ? "بيانات تجريبية" : "Sample records"}</span>
        </div>
      </section>
      <CompanyRecordDetails model={model} />
      {toast && (
        <Toast message={toast} onClose={() => setToast("")} closeLabel={copy.common.close} />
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
