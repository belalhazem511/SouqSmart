"use client";
import { useMemo, useState } from "react";
import { adminRecords } from "../../data/admin-portal.data";
import type { AdminLocale, AdminRecord } from "../../types/admin-portal.types";
import { type Section, type Copy, type Translator } from "../AdminReferencePrimitives";

export function useAdminWorkspace({
  locale,
  section,
  copy,
  query,
  initialRecordId,
}: {
  locale: AdminLocale;
  section: Section;
  copy: Copy;
  query: string;
  initialRecordId?: string;
}) {
  const t: Translator = (en, ar) => (locale === "ar" ? ar : en);
  const [records, setRecords] = useState<AdminRecord[]>(() =>
    section === "overview"
      ? []
      : section === "payments"
        ? [...adminRecords[locale].payments, ...adminRecords[locale].refunds]
        : [...adminRecords[locale][section]],
  );
  const [selected, setSelected] = useState<string | null>(
    () => records.find((record) => record.id === initialRecordId)?.id ?? records[0]?.id ?? null,
  );
  const [search, setSearch] = useState("");
  const [status, setStatus] = useState("all");
  const [owner, setOwner] = useState("all");
  const [tab, setTab] = useState(() =>
    section === "payments" &&
    adminRecords[locale].refunds.some((record) => record.id === initialRecordId)
      ? 2
      : 0,
  );
  const [notice, setNotice] = useState("");
  const [range, setRange] = useState("all");
  const [draftRecord, setDraftRecord] = useState<AdminRecord | null>(null);
  const [settings, setSettings] = useState([true, true, false, false]);
  const [policyNotes, setPolicyNotes] = useState("");
  const base = useMemo(() => {
    if (section === "payments" && tab === 2)
      return records.filter((r) => adminRecords[locale].refunds.some((x) => x.id === r.id));
    if (section === "payments") {
      const payments = records.filter(
        (r) => !adminRecords[locale].refunds.some((x) => x.id === r.id),
      );
      return tab === 1
        ? payments.filter((r) => r.status === "pending" || r.status === "reconciliation")
        : payments;
    }
    return records;
  }, [records, section, tab, locale]);
  const rows = base.filter(
    (r) =>
      (status === "all" || r.status === status) &&
      (owner === "all" || r.owner === owner) &&
      (range === "all" || r.date.startsWith("08")) &&
      [query, search].every((q) =>
        [r.id, r.title, r.owner, r.subtitle].some((x) =>
          x.toLowerCase().includes(q.trim().toLowerCase()),
        ),
      ),
  );
  const current = draftRecord ?? rows.find((r) => r.id === selected);
  const save = (r: AdminRecord) => {
    setRecords((old) =>
      old.some((x) => x.id === r.id) ? old.map((x) => (x.id === r.id ? r : x)) : [...old, r],
    );
    setNotice(t("Saved locally in preview", "تم الحفظ محليًا في المعاينة"));
    setDraftRecord(null);
  };
  const changeTab = (n: number) => {
    setTab(n);
    setStatus("all");
    setOwner("all");
    setSelected(section === "access" ? (records[0]?.id ?? null) : null);
    setDraftRecord(null);
  };
  return {
    section,
    copy,
    locale,
    query,
    t,
    records,
    selected,
    setSelected,
    search,
    setSearch,
    status,
    setStatus,
    owner,
    setOwner,
    tab,
    notice,
    setNotice,
    range,
    setRange,
    setDraftRecord,
    settings,
    setSettings,
    policyNotes,
    setPolicyNotes,
    base,
    rows,
    current,
    save,
    changeTab,
  };
}
export type AdminWorkspaceModel = ReturnType<typeof useAdminWorkspace>;
