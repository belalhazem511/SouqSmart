"use client";
import { useState } from "react";
import { adminRecords } from "../data/admin-portal.data";
import type { AdminRecord } from "../types/admin-portal.types";
import {
  Panel,
  Button,
  Badge,
  Field,
  type Copy,
  type Translator,
} from "./AdminReferencePrimitives";
import s from "../admin-reference.module.css";

export function QuotationDetail({
  record,
  copy,
  t,
  onSave,
}: {
  record: AdminRecord;
  copy: Copy;
  t: Translator;
  onSave: (r: AdminRecord) => void;
}) {
  const [owner, setOwner] = useState(record.owner);
  const [note, setNote] = useState("");
  const [contact, setContact] = useState(
    record.notes?.some((n) => n === "Contact confirmed") ?? false,
  );
  return (
    <div className={s.quotationDetail}>
      <Panel
        title={record.id + " · " + record.title}
        action={<Badge status={record.status} copy={copy} />}
      >
        <div className={s.facts}>
          <div className={s.fact}>
            <span>{t("Customer", "العميل")}</span>
            <strong>{record.title}</strong>
          </div>
          <div className={s.fact}>
            <span>{t("Property", "العقار")}</span>
            <strong>{record.subtitle}</strong>
          </div>
          <div className={s.fact}>
            <span>{t("Selected Brand", "العلامة")}</span>
            <strong>{record.value ?? "—"}</strong>
          </div>
          <div className={s.fact}>
            <span>{t("Submission Date", "تاريخ الإرسال")}</span>
            <strong>{record.date}</strong>
          </div>
        </div>
        <h3 className={s.subheading}>{t("Room Requirements", "متطلبات الغرف")}</h3>
        <p className={s.muted}>{record.subtitle}</p>
        <p className={s.muted}>
          {t(
            "Individual room quantities are not available in the current preview data.",
            "كميات الغرف التفصيلية غير متاحة في بيانات المعاينة الحالية.",
          )}
        </p>
        <div className={s.fields}>
          <Panel title={t("Attachments", "المرفقات")}>
            <p className={s.muted}>{t("No files available", "لا توجد ملفات")}</p>
          </Panel>
          <Panel title={t("Activity Timeline", "سجل النشاط")}>
            <ul className={s.timeline}>
              <li>
                {copy.status[record.status]} · {record.date}
              </li>
              {record.notes?.map((n, i) => (
                <li key={i}>{n}</li>
              ))}
            </ul>
          </Panel>
        </div>
      </Panel>
      <Panel title={t("Actions", "الإجراءات")}>
        <form
          className={s.editorForm}
          onSubmit={(e) => {
            e.preventDefault();
            onSave({
              ...record,
              owner,
              notes: [
                ...(record.notes ?? []).filter((n) => n !== "Contact confirmed"),
                ...(contact ? ["Contact confirmed"] : []),
                ...(note.trim() ? [note.trim()] : []),
              ],
            });
            setNote("");
          }}
        >
          <Field label={t("Assign Company", "تعيين شركة")}>
            <select value={owner} onChange={(e) => setOwner(e.target.value)}>
              {[...new Set([owner, ...adminRecords.en.companies.map((r) => r.title)])].map((n) => (
                <option key={n}>{n}</option>
              ))}
            </select>
          </Field>
          <Button
            icon="message-square"
            onClick={() =>
              setNote(t("Information requested in local preview", "تم تجهيز طلب معلومات محلي"))
            }
          >
            {copy.common.requestInfo}
          </Button>
          <label className={s.switchRow}>
            <span>{t("Contact Confirmed", "تم تأكيد التواصل")}</span>
            <input
              type="checkbox"
              role="switch"
              checked={contact}
              onChange={(e) => setContact(e.target.checked)}
            />
          </label>
          <Field label={t("Internal Note (Admin Only)", "ملاحظة داخلية")}>
            <textarea
              rows={6}
              maxLength={500}
              value={note}
              onChange={(e) => setNote(e.target.value)}
            />
          </Field>
          <Button primary type="submit" icon="save">
            {t("Save Update", "حفظ التحديث")}
          </Button>
        </form>
      </Panel>
    </div>
  );
}
