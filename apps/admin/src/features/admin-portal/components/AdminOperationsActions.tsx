"use client";

import { useState, type FormEvent } from "react";
import type { AdminSection, AdminStatus } from "../types/admin-portal.types";
import styles from "../admin-portal.module.css";

type Action = { status: AdminStatus; label: string };

function availableActions(section: AdminSection, status: AdminStatus, ar: boolean): Action[] {
  if (section === "shipments" || section === "orders") {
    if (status === "processing")
      return [{ status: "shipped", label: ar ? "تسجيل الشحن التجريبي" : "Record dispatch" }];
    if (status === "shipped")
      return [{ status: "delivered", label: ar ? "تسجيل التسليم التجريبي" : "Record delivery" }];
  }
  if (section === "support") {
    if (status !== "resolved")
      return [
        { status, label: ar ? "إضافة رد محلي" : "Add local reply" },
        { status: "resolved", label: ar ? "إغلاق الحالة في المعاينة" : "Resolve preview case" },
      ];
  }
  if (section === "returns" && (status === "pending" || status === "progress"))
    return [
      { status: "approved", label: ar ? "تسجيل توصية قبول" : "Record approval recommendation" },
      { status: "revision", label: ar ? "طلب معلومات إضافية" : "Request more information" },
    ];
  if (section === "returns" && status === "revision")
    return [{ status: "progress", label: ar ? "إعادة للمراجعة" : "Return to review" }];
  if (section === "refunds" && status === "pending")
    return [{ status: "draft", label: ar ? "تجهيز مسودة مراجعة" : "Prepare review draft" }];
  if (section === "refunds" && status === "draft")
    return [{ status: "draft", label: ar ? "إضافة ملاحظة مراجعة" : "Add review note" }];
  return [];
}

export function AdminOperationsActions({
  section,
  status,
  notes,
  ar,
  onApply,
}: {
  section: AdminSection;
  status: AdminStatus;
  notes: string[];
  ar: boolean;
  onApply: (status: AdminStatus, note: string) => void;
}) {
  const [note, setNote] = useState("");
  const [choice, setChoice] = useState(0);
  const actions = availableActions(section, status, ar);
  const action = actions[choice] ?? actions[0];

  function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (!action || !note.trim()) return;
    onApply(action.status, `${action.label}: ${note.trim()}`);
    setNote("");
    setChoice(0);
  }

  return (
    <div className={styles.operations}>
      {notes.length > 0 && (
        <section
          className={styles.operationHistory}
          aria-label={ar ? "سجل المعاينة" : "Preview activity"}
        >
          <h3>{ar ? "سجل المعاينة" : "Preview activity"}</h3>
          <ol>
            {notes.map((entry, index) => (
              <li key={index}>{entry}</li>
            ))}
          </ol>
        </section>
      )}
      {action ? (
        <form className={styles.operationForm} onSubmit={submit}>
          <label>
            <span>{ar ? "الإجراء" : "Action"}</span>
            <select
              value={actions[choice] ? choice : 0}
              onChange={(event) => setChoice(Number(event.target.value))}
            >
              {actions.map((item, index) => (
                <option value={index} key={item.label}>
                  {item.label}
                </option>
              ))}
            </select>
          </label>
          <label>
            <span>{ar ? "ملاحظة أو نتيجة المراجعة" : "Review note or outcome"}</span>
            <textarea
              required
              maxLength={500}
              rows={3}
              value={note}
              onChange={(event) => setNote(event.target.value)}
              placeholder={ar ? "أدخل ملاحظة تجريبية فقط" : "Enter a sample note only"}
            />
          </label>
          <div className={styles.operationFooter}>
            <small>
              {ar
                ? "لا يتم إرسال أي بيانات أو تنفيذ أي عملية مالية."
                : "No data is sent and no financial transaction is executed."}
            </small>
            <button className={styles.primaryButton} disabled={!note.trim()} type="submit">
              {ar ? "حفظ في المعاينة" : "Save preview action"}
            </button>
          </div>
        </form>
      ) : (
        <p className={styles.operationHint}>
          {ar
            ? "لا توجد إجراءات إضافية متاحة لهذه الحالة في المعاينة."
            : "No further preview actions are available for this status."}
        </p>
      )}
    </div>
  );
}
