"use client";
import { useState } from "react";
import { Icon } from "@souq-smart/ui";
import { getAdminCopy } from "../data/admin-portal.data";
import type { AdminRecord, AdminStatus } from "../types/admin-portal.types";
import {
  Panel,
  Button,
  Badge,
  Field,
  Tabs,
  Logo,
  ProductImage,
  type Section,
  type Copy,
  type Translator,
} from "./AdminReferencePrimitives";
import { AdminOperationsActions } from "./AdminOperationsActions";
import s from "../admin-reference.module.css";

export function Editor({
  section,
  record,
  copy,
  t,
  onClose,
  onSave,
}: {
  section: Section;
  record: AdminRecord;
  copy: Copy;
  t: Translator;
  onClose: () => void;
  onSave: (r: AdminRecord) => void;
}) {
  const [draft, setDraft] = useState(record);
  const [tab, setTab] = useState(0);
  const [message, setMessage] = useState("");
  const [permissions, setPermissions] = useState<string[]>([]);
  const [note, setNote] = useState("");
  const change = (key: keyof AdminRecord, value: string) =>
    setDraft((d) => ({ ...d, [key]: value }));
  const isProduct = section === "products",
    isCompany = section === "companies",
    isAccess = section === "access";
  const title = isProduct
    ? t("Edit Product", "تعديل المنتج")
    : isCompany
      ? t("Company Details", "تفاصيل الشركة")
      : isAccess
        ? t("Company Staff Permission Editor", "محرر صلاحيات موظفي الشركة")
        : section === "orders"
          ? t("Order", "الطلب") + " " + record.id
          : t("Return / Refund Details", "تفاصيل الإرجاع والاسترداد");
  return (
    <section className={s.editor}>
      <div className={s.editorHeading}>
        <h2>{title}</h2>
        <button type="button" className={s.close} onClick={onClose} aria-label={copy.common.close}>
          <Icon name="x" size={18} />
        </button>
      </div>
      <div className={s.editorIdentity}>
        {isProduct ? (
          <ProductImage name={draft.title} />
        ) : isCompany ? (
          <Logo name={draft.title} />
        ) : null}
        <div>
          <h3>{draft.title}</h3>
          <small>
            {draft.id} · {draft.subtitle}
          </small>
        </div>
        <Badge status={draft.status} copy={copy} />
      </div>
      {isCompany || isProduct || isAccess ? (
        <form
          className={s.editorForm}
          onSubmit={(e) => {
            e.preventDefault();
            if (!draft.title.trim() || !draft.owner.trim()) {
              setMessage(t("Name and owner are required.", "الاسم والمسؤول مطلوبان."));
              return;
            }
            onSave({
              ...draft,
              title: draft.title.trim(),
              owner: draft.owner.trim(),
              ...(isAccess
                ? {
                    notes: [
                      ...(draft.notes ?? []),
                      `${t("Preview permission draft", "مسودة صلاحيات")}: ${permissions.join(", ")}`,
                    ],
                  }
                : {}),
            });
            setMessage(t("Saved locally for this preview.", "تم الحفظ محليًا للمعاينة."));
          }}
        >
          {isCompany && (
            <Tabs
              items={[
                t("General", "عام"),
                t("Services", "الخدمات"),
                t("Configuration", "الإعدادات"),
              ]}
              active={tab}
              onChange={setTab}
            />
          )}
          {(!isCompany || tab === 0) && (
            <>
              <h3>
                {isCompany
                  ? t("Company Information", "بيانات الشركة")
                  : isProduct
                    ? t("Product Information", "بيانات المنتج")
                    : t("Staff Account", "حساب الموظف")}
              </h3>
              <div className={s.fields}>
                <Field
                  label={
                    isProduct
                      ? t("Product Name", "اسم المنتج")
                      : isCompany
                        ? t("Company Name", "اسم الشركة")
                        : t("Name", "الاسم")
                  }
                >
                  <input
                    required
                    maxLength={120}
                    value={draft.title}
                    onChange={(e) => change("title", e.target.value)}
                  />
                </Field>
                <Field label={t("Company / Owner", "الشركة / المسؤول")}>
                  <input
                    required
                    maxLength={120}
                    value={draft.owner}
                    onChange={(e) => change("owner", e.target.value)}
                  />
                </Field>
                <Field label={t("Description", "الوصف")}>
                  <textarea
                    rows={3}
                    maxLength={1000}
                    value={draft.subtitle}
                    onChange={(e) => change("subtitle", e.target.value)}
                  />
                </Field>
                <Field
                  label={
                    isProduct
                      ? t("Variants", "الأنواع")
                      : t("Reference information", "بيانات المرجع")
                  }
                >
                  <input
                    maxLength={200}
                    value={draft.value ?? ""}
                    onChange={(e) => change("value", e.target.value)}
                  />
                </Field>
                <Field label={t("Status", "الحالة")}>
                  <select
                    value={draft.status}
                    onChange={(e) =>
                      setDraft((d) => ({ ...d, status: e.target.value as AdminStatus }))
                    }
                  >
                    {(
                      [
                        "draft",
                        "active",
                        "approved",
                        "pending",
                        "revision",
                        "paused",
                        "disabled",
                      ] as AdminStatus[]
                    ).map((st) => (
                      <option value={st} key={st}>
                        {copy.status[st]}
                      </option>
                    ))}
                  </select>
                </Field>
              </div>
            </>
          )}
          {isCompany && tab !== 0 && (
            <>
              <h3>
                {tab === 1
                  ? t("Service Regions & Services", "المناطق والخدمات")
                  : t("Order & Payment Responsibilities", "مسؤوليات الطلبات والمدفوعات")}
              </h3>
              <Field label={t("Local configuration notes", "ملاحظات الإعداد المحلي")}>
                <textarea
                  rows={5}
                  maxLength={2000}
                  value={draft.notes?.join("\n") ?? ""}
                  onChange={(e) => setDraft((d) => ({ ...d, notes: e.target.value.split("\n") }))}
                />
              </Field>
              <p className={s.muted}>{copy.common.sampleNotice}</p>
            </>
          )}
          {isAccess && (
            <>
              <h3>{t("Assign Scoped Role(s)", "تحديد الصلاحيات")}</h3>
              <div className={s.checkGrid}>
                {[
                  t("Orders Manager", "إدارة الطلبات"),
                  t("Catalog Editor", "تحرير الكتالوج"),
                  t("Finance Viewer", "عرض المالية"),
                  t("Reports Viewer", "عرض التقارير"),
                  t("Company Admin", "مدير الشركة"),
                ].map((x) => (
                  <label key={x}>
                    <input
                      type="checkbox"
                      checked={permissions.includes(x)}
                      onChange={(e) =>
                        setPermissions((p) =>
                          e.target.checked ? [...p, x] : p.filter((v) => v !== x),
                        )
                      }
                    />
                    {x}
                  </label>
                ))}
              </div>
              <div className={s.info}>
                <Icon name="shield-check" size={20} />
                {copy.accessPolicy.description}
              </div>
            </>
          )}
          <div className={s.editorFooter}>
            <Button onClick={onClose}>{copy.common.cancel}</Button>
            <Button type="submit" primary icon="check">
              {isAccess ? t("Save Permissions", "حفظ الصلاحيات") : copy.common.save}
            </Button>
          </div>
        </form>
      ) : (
        <div className={s.stack}>
          <div className={s.fields}>
            <div className={s.fact}>
              <span>{t("Company / Owner", "الشركة")}</span>
              <strong>{record.owner}</strong>
            </div>
            <div className={s.fact}>
              <span>{t("Updated", "التحديث")}</span>
              <strong>{record.date}</strong>
            </div>
            <div className={s.fact}>
              <span>{t("Total / Value", "الإجمالي")}</span>
              <strong>{record.value ?? "—"}</strong>
            </div>
            <div className={s.fact}>
              <span>{copy.common.status}</span>
              <Badge status={record.status} copy={copy} />
            </div>
          </div>
          <Panel
            title={
              section === "orders"
                ? t("Order Information", "بيانات الطلب")
                : t("Transaction Information", "بيانات المعاملة")
            }
          >
            <p className={s.muted}>{record.subtitle}</p>
            <p className={s.muted}>
              {t(
                "Detailed line items and financial evidence are not available in this preview.",
                "تفاصيل البنود والمستندات المالية غير متاحة في هذه المعاينة.",
              )}
            </p>
          </Panel>
          {section === "orders" && (
            <AdminOperationsActions
              section="orders"
              status={record.status}
              notes={record.notes ?? []}
              ar={copy.brandTagline !== getAdminCopy("en").brandTagline}
              onApply={(status, text) =>
                onSave({ ...record, status, notes: [...(record.notes ?? []), text] })
              }
            />
          )}
          {section === "payments" && (
            <form
              className={s.editorForm}
              onSubmit={(e) => {
                e.preventDefault();
                onSave({ ...record, notes: [...(record.notes ?? []), note.trim()] });
                setNote("");
                setMessage(t("Review note saved locally.", "تم حفظ الملاحظة محليًا."));
              }}
            >
              <Field label={t("Review note", "ملاحظة المراجعة")}>
                <textarea
                  required
                  maxLength={500}
                  value={note}
                  onChange={(e) => setNote(e.target.value)}
                  rows={4}
                />
              </Field>
              <Button primary type="submit" disabled={!note.trim()}>
                {t("Save review note", "حفظ ملاحظة المراجعة")}
              </Button>
            </form>
          )}
          {!!record.notes?.length && (
            <Panel title={t("Activity Timeline", "سجل النشاط")}>
              <ul className={s.timeline}>
                {record.notes.map((n, i) => (
                  <li key={i}>{n}</li>
                ))}
              </ul>
            </Panel>
          )}
        </div>
      )}
      {message && (
        <p role="status" className={s.info}>
          {message}
        </p>
      )}
    </section>
  );
}

export { QuotationDetail } from "./QuotationDetail";
