"use client";

import { useState, type FormEvent } from "react";
import { companyRecords, getCompanySectionTitle } from "../data/company-portal.data";
import type {
  CompanyRecord,
  CompanyResourceSection,
  CompanyStatus,
} from "../types/company-portal.types";

import type { CompanySectionContentProps } from "../types/section-props";

import { usePortalRecords } from "@souq-smart/ui";
export function useCompanyRecords({ locale, copy, section, query }: CompanySectionContentProps) {
  const isRtl = locale === "ar";
  const page = getCompanySectionTitle(locale, section);
  const initial =
    section === "overview" ? [] : companyRecords[locale][section as CompanyResourceSection];
  const table = usePortalRecords<CompanyRecord>(initial, query);
  const [createOpen, setCreateOpen] = useState(false);
  const [newTitle, setNewTitle] = useState("");
  const [newValue, setNewValue] = useState("");
  const [stockDraft, setStockDraft] = useState("24");
  const { setRecords, selectedRecord, setSelectedId, setToast } = table;

  function selectRecord(record: CompanyRecord) {
    setSelectedId(record.id);
    const stock = record.value?.match(/(\d+)\s*(?:units?|قطعة|قطع)/i)?.[1];
    setStockDraft(stock ?? "");
  }

  function updateRecordStatus(nextStatus: CompanyStatus) {
    if (!selectedRecord) return;
    setRecords((current) =>
      current.map((record) =>
        record.id === selectedRecord.id ? { ...record, status: nextStatus } : record,
      ),
    );
    setToast(isRtl ? "تم تحديث الحالة في المعاينة المحلية" : "Status updated in the local preview");
  }

  function createLocalRecord(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    const cleanTitle = newTitle.trim();
    if (!cleanTitle || cleanTitle.length > 120 || newValue.length > 300) return;
    const prefix = section === "offers" ? "OF" : section === "support" ? "TK" : "PO";
    const nextRecord: CompanyRecord = {
      id: `${prefix}-${Array.from(crypto.getRandomValues(new Uint32Array(4)), (value) => value.toString(16).padStart(8, "0")).join("")}`,
      title: cleanTitle,
      subtitle: isRtl ? "تمت إضافته إلى بيانات المعاينة" : "Added to preview data",
      customer: copy.companyName,
      date: new Date().toLocaleDateString(isRtl ? "ar-EG" : "en-GB", {
        day: "2-digit",
        month: "short",
        year: "numeric",
      }),
      status: "draft",
      value: newValue.trim() || (isRtl ? "لم تُحدد قيمة" : "Value not set"),
    };
    setRecords((current) => [nextRecord, ...current]);
    table.setTableQuery("");
    table.setStatusFilter("all");
    setSelectedId(nextRecord.id);
    setCreateOpen(false);
    setNewTitle("");
    setNewValue("");
    setToast(isRtl ? "تمت إضافة سجل تجريبي محليًا فقط" : "A sample record was added locally only");
  }

  const createLabel =
    section === "offers"
      ? isRtl
        ? "إنشاء مسودة عرض"
        : "Create offer draft"
      : section === "products"
        ? isRtl
          ? "إضافة عرض منتج"
          : "Add seller offer"
        : section === "support"
          ? isRtl
            ? "تذكرة جديدة"
            : "New ticket"
          : "";
  const canCreate = section === "offers" || section === "products" || section === "support";

  return {
    ...table,
    section,
    locale,
    copy,
    isRtl,
    page,
    createOpen,
    setCreateOpen,
    newTitle,
    setNewTitle,
    newValue,
    setNewValue,
    stockDraft,
    setStockDraft,
    selectRecord,
    updateRecordStatus,
    createLocalRecord,
    createLabel,
    canCreate,
  };
}
export type CompanyRecordsModel = ReturnType<typeof useCompanyRecords>;
