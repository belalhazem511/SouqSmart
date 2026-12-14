"use client";

import { Icon } from "@souq-smart/ui";
import styles from "../company-portal.module.css";

import { type CompanyRecordsModel } from "./useCompanyRecords";
export function CreateRecordForm({ model }: { model: CompanyRecordsModel }) {
  const {
    section,
    copy,
    isRtl,
    createOpen,
    setCreateOpen,
    newTitle,
    setNewTitle,
    newValue,
    setNewValue,
    createLocalRecord,
  } = model;
  return (
    <>
      {createOpen && (
        <form className={styles.createForm} onSubmit={createLocalRecord}>
          <label>
            <span>
              {section === "support"
                ? isRtl
                  ? "عنوان التذكرة"
                  : "Ticket title"
                : isRtl
                  ? "اسم العنصر"
                  : "Item name"}
            </span>
            <input
              required
              maxLength={120}
              value={newTitle}
              onChange={(event) => setNewTitle(event.target.value)}
              placeholder={isRtl ? "اكتب عنوانًا واضحًا" : "Enter a clear title"}
            />
          </label>
          <label>
            <span>
              {section === "support"
                ? isRtl
                  ? "نوع الطلب"
                  : "Request type"
                : isRtl
                  ? "قيمة توضيحية"
                  : "Preview value"}
            </span>
            <input
              maxLength={300}
              value={newValue}
              onChange={(event) => setNewValue(event.target.value)}
              placeholder={
                section === "support"
                  ? isRtl
                    ? "مثال: استفسار عن الطلب"
                    : "e.g. Order question"
                  : isRtl
                    ? "مثال: 1,450 ج.م · 10 قطع"
                    : "e.g. EGP 1,450 · 10 units"
              }
            />
          </label>
          <div>
            <button className={styles.primaryButton} type="submit">
              <Icon name="save" size={15} />
              {copy.common.draft}
            </button>
            <button
              className={styles.outlineButton}
              type="button"
              onClick={() => setCreateOpen(false)}
            >
              {copy.common.cancel}
            </button>
          </div>
        </form>
      )}
    </>
  );
}
