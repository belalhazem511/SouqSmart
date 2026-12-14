"use client";

import { Icon } from "@souq-smart/ui";
import { CompanyOperationsActions } from "./CompanyOperationsActions";
import styles from "../company-portal.module.css";

import { StatusPill } from "./CompanyFeedback";
import { type CompanyRecordsModel } from "./useCompanyRecords";
export function CompanyRecordDetails({ model }: { model: CompanyRecordsModel }) {
  const {
    section,
    copy,
    isRtl,
    setRecords,
    setSelectedId,
    setToast,
    stockDraft,
    setStockDraft,
    selectedRecord,
    updateRecordStatus,
  } = model;
  return (
    <>
      {selectedRecord && (
        <section className={styles.detailPanel}>
          <div className={styles.detailTop}>
            <div>
              <span className={styles.eyebrow}>
                {copy.common.reference} · {selectedRecord.id}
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
              <small>{copy.common.customer}</small>
              <strong>{selectedRecord.customer}</strong>
            </div>
            <div>
              <small>{copy.common.date}</small>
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
          <div className={styles.detailActions}>
            {section === "requests" && (
              <>
                <button
                  className={styles.primaryButton}
                  type="button"
                  disabled={!["pending", "submitted"].includes(selectedRecord.status)}
                  onClick={() => updateRecordStatus("progress")}
                >
                  <Icon name="file-text" size={15} />
                  {isRtl ? "بدء تجهيز العرض" : "Prepare offer"}
                </button>
                <button
                  className={styles.outlineButton}
                  type="button"
                  onClick={() =>
                    setToast(
                      isRtl
                        ? "تم تجهيز استفسار في المعاينة فقط"
                        : "Clarification request prepared in preview only",
                    )
                  }
                >
                  <Icon name="message-square" size={15} />
                  {isRtl ? "طلب توضيح" : "Ask for information"}
                </button>
              </>
            )}
            {section === "offers" && (
              <button
                className={styles.primaryButton}
                type="button"
                disabled={!["draft", "quoted", "revision"].includes(selectedRecord.status)}
                onClick={() => updateRecordStatus("submitted")}
              >
                <Icon name="send" size={15} />
                {isRtl ? "تحديد كمرسل في المعاينة" : "Mark as sent in preview"}
              </button>
            )}

            {section === "products" && (
              <div className={styles.stockEditor}>
                <label>
                  <span>{isRtl ? "الكمية المتاحة" : "Available stock"}</span>
                  <input
                    type="number"
                    min="0"
                    max="99999"
                    value={stockDraft}
                    onChange={(event) => setStockDraft(event.target.value)}
                  />
                </label>
                <button
                  className={styles.primaryButton}
                  type="button"
                  disabled={!/^\d+$/.test(stockDraft) || Number(stockDraft) > 99999}
                  onClick={() => {
                    setRecords((current) =>
                      current.map((record) =>
                        record.id === selectedRecord.id
                          ? {
                              ...record,
                              value: `${record.value?.split("·")[0]?.trim() ?? ""} · ${stockDraft} ${isRtl ? "قطعة" : "units"}`,
                              status: ["active", "lowStock"].includes(record.status)
                                ? Number(stockDraft) === 0
                                  ? "paused"
                                  : Number(stockDraft) <= 3
                                    ? "lowStock"
                                    : "active"
                                : record.status,
                            }
                          : record,
                      ),
                    );
                    setToast(
                      isRtl ? "تم تحديث المخزون في المعاينة فقط" : "Stock updated in preview only",
                    );
                  }}
                >
                  <Icon name="save" size={15} />
                  {isRtl ? "حفظ المخزون" : "Save stock"}
                </button>
              </div>
            )}
          </div>
          {["shipments", "returns", "orders", "support"].includes(section) && (
            <CompanyOperationsActions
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
    </>
  );
}
