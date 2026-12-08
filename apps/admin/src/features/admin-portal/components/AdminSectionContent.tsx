"use client";

import { useMemo, useState } from "react";
import { Icon } from "@souq-smart/ui";
import { adminRecords, getAdminSectionTitle, getAdminCopy } from "../data/admin-portal.data";
import type { AdminLocale, AdminRecord, AdminResourceSection, AdminSection, AdminStatus } from "../types/admin-portal.types";
import { AdminOperationsActions } from "./AdminOperationsActions";
import styles from "../admin-portal.module.css";

type AdminCopy = ReturnType<typeof getAdminCopy>;

type AdminSectionContentProps = {
  locale: AdminLocale;
  section: AdminSection;
  copy: AdminCopy;
  query: string;
};

const chartHeights = [38, 52, 46, 64, 72, 67, 88];

function StatusPill({ status, label }: { status: AdminStatus; label: string }) {
  return <span className={`${styles.statusPill} ${styles[`status_${status}`]}`}>{label}</span>;
}

function StatCard({ icon, label, value, delta, note, index }: {
  icon: "shopping-bag" | "building-2" | "clipboard-list" | "headset";
  label: string;
  value: string;
  delta: string;
  note: string;
  index: number;
}) {
  return (
    <article className={styles.statCard} style={{ animationDelay: `${index * 45}ms` }}>
      <div className={styles.statTop}><span className={styles.statIcon}><Icon name={icon} size={19} /></span><span className={styles.statDelta}>{delta}</span></div>
      <div className={styles.statValue}>{value}</div>
      <div className={styles.statLabel}>{label}</div>
      <div className={styles.statNote}>{note}</div>
    </article>
  );
}

export function AdminSectionContent({ locale, section, copy, query }: AdminSectionContentProps) {
  const isRtl = locale === "ar";
  const page = getAdminSectionTitle(locale, section);
  const [records, setRecords] = useState<AdminRecord[]>(() =>
    section === "overview" ? [] : [...adminRecords[locale][section as AdminResourceSection]],
  );
  const [statusFilter, setStatusFilter] = useState("all");
  const [tableQuery, setTableQuery] = useState("");
  const [selectedId, setSelectedId] = useState<string | null>(null);
  const [toast, setToast] = useState("");
  const [displayName, setDisplayName] = useState("SouqSmart");
  const [draftSaved, setDraftSaved] = useState(false);
  const filteredRecords = useMemo(() => records.filter((record) => {
    const searchableValues = [record.id, record.title, record.subtitle, record.owner].map((value) => value.toLocaleLowerCase());
    const globalSearch = query.trim().toLocaleLowerCase();
    const localSearch = tableQuery.trim().toLocaleLowerCase();
    const matchesGlobal = !globalSearch || searchableValues.some((value) => value.includes(globalSearch));
    const matchesLocal = !localSearch || searchableValues.some((value) => value.includes(localSearch));
    const matchesStatus = statusFilter === "all" || record.status === statusFilter;
    return matchesGlobal && matchesLocal && matchesStatus;
  }), [records, query, tableQuery, statusFilter]);
  const selectedRecord = records.find((record) => record.id === selectedId) ?? null;

  function updateRecordStatus(nextStatus: AdminStatus) {
    if (!selectedRecord) return;
    setRecords((current) => current.map((record) => record.id === selectedRecord.id ? { ...record, status: nextStatus } : record));
    setToast(isRtl ? "تم تحديث حالة سجل المعاينة محليًا" : "Preview record updated locally");
  }

  const statusOptions = Array.from(new Set(records.map((record) => record.status)));

  if (section === "overview") {
    return (
      <div className={styles.sectionPage}>
        <div className={styles.pageHeading}><div><span className={styles.eyebrow}>{copy.workspace}</span><h1>{page.title}</h1><p>{page.description}</p></div><span className={styles.previewPill}><Icon name="eye" size={14} />{copy.preview}</span></div>
        <div className={styles.statsGrid}>
          {copy.stats.map((stat, index) => <StatCard key={stat.label} icon={(["shopping-bag", "building-2", "clipboard-list", "headset"] as const)[index]} {...stat} index={index} />)}
        </div>
        <div className={styles.dashboardGrid}>
          <section className={styles.panel + " " + styles.chartPanel}>
            <div className={styles.panelHeading}><div><h2>{copy.chartTitle}</h2><p>{copy.chartSubtitle}</p></div><span className={styles.selectLike}><Icon name="calendar" size={15} />{isRtl ? "آخر 7 أشهر" : "Last 7 months"}<Icon name="chevron-down" size={14} /></span></div>
            <div className={styles.chartLegend}><span><i />{copy.chartValue}</span><strong>1,284 <small>+12.8%</small></strong></div>
            <div className={styles.barChart} role="img" aria-label={copy.chartSubtitle}>
              {chartHeights.map((height, index) => <div className={styles.barGroup} key={copy.months[index]}><div className={styles.barTrack}><span className={styles.barFill} style={{ height: `${height}%` }} /></div><small>{copy.months[index]}</small></div>)}
            </div>
          </section>
          <section className={styles.panel + " " + styles.activityPanel}>
            <div className={styles.panelHeading}><div><h2>{copy.activityTitle}</h2><p>{isRtl ? "أحدث العناصر التي تحتاج متابعة" : "Latest items requiring follow-up"}</p></div><span className={styles.panelIcon}><Icon name="activity" size={18} /></span></div>
            <div className={styles.activityList}>
              {copy.activity.map((item) => <article className={styles.activityItem} key={item.title}><span className={`${styles.activityMarker} ${styles[`activity_${item.tone}`]}`} /><div><strong>{item.title}</strong><p>{item.detail}</p><small>{item.time}</small></div></article>)}
            </div>
            <div className={styles.activityFoot}><span>{isRtl ? "كل البيانات المعروضة تجريبية" : "All displayed activity is sample data"}</span><Icon name="arrow-up-right" size={15} /></div>
          </section>
        </div>
        <section className={styles.noticeBar}><Icon name="shield-check" size={19} /><div><strong>{isRtl ? "مساحة تشغيل تجريبية" : "Preview operations environment"}</strong><p>{copy.common.sampleNotice}</p></div></section>
      </div>
    );
  }

  if (section === "settings") {
    return (
      <div className={styles.sectionPage}>
        <div className={styles.pageHeading}><div><span className={styles.eyebrow}>{copy.workspace}</span><h1>{page.title}</h1><p>{page.description}</p></div><span className={styles.previewPill}><Icon name="eye" size={14} />{copy.preview}</span></div>
        <section className={styles.panel + " " + styles.settingsPanel}>
          <div className={styles.panelHeading}><div><h2>{copy.settings.title}</h2><p>{copy.settings.description}</p></div><span className={styles.panelIcon}><Icon name="sliders" size={18} /></span></div>
          <div className={styles.settingsList}>{copy.settings.groups.map((group, index) => <article className={styles.settingRow} key={group.title}><span className={styles.settingIndex}>{String(index + 1).padStart(2, "0")}</span><div className={styles.settingText}><strong>{group.title}</strong><p>{group.detail}</p></div><span className={`${styles.settingState} ${group.tone === "success" ? styles.settingConfigured : styles.settingPending}`}>{group.state}</span><Icon name="chevron-right" size={16} /></article>)}</div>
        </section>
        <section className={styles.panel}>
          <div className={styles.panelHeading}><div><h2>{isRtl ? "مسودة إعدادات العرض" : "Display settings draft"}</h2><p>{isRtl ? "تعديل محلي لا يغير هوية المنصة المنشورة." : "Local edits do not change the published marketplace."}</p></div></div>
          <form className={styles.operationForm} onSubmit={event => { event.preventDefault(); setDraftSaved(true); }}>
            <label><span>{isRtl ? "اسم العرض" : "Display name"}</span><input required maxLength={80} value={displayName} onChange={event => { setDisplayName(event.target.value); setDraftSaved(false); }} /></label>
            <div className={styles.operationFooter}><span role="status">{draftSaved ? (isRtl ? "تم حفظ المسودة محليًا" : "Draft saved for this session") : ""}</span><button className={styles.primaryButton} disabled={!displayName.trim()} type="submit">{copy.common.save}</button></div>
          </form>
        </section>
        <section className={styles.noticeBar}><Icon name="lock" size={19} /><div><strong>{isRtl ? "لا توجد سياسات مالية مفعّلة" : "No commercial policy is activated"}</strong><p>{isRtl ? "تظل العمولات والاشتراكات والضرائب والتسويات غير مُعدة حتى اعتماد القرارات المطلوبة." : "Commissions, subscriptions, taxes and settlements remain unconfigured until the required decisions are approved."}</p></div></section>
      </div>
    );
  }

  if (section === "access") {
    return (
      <div className={styles.sectionPage}>
        <div className={styles.pageHeading}><div><span className={styles.eyebrow}>{copy.workspace}</span><h1>{page.title}</h1><p>{page.description}</p></div><span className={styles.previewPill}><Icon name="eye" size={14} />{copy.preview}</span></div>
        <section className={styles.panel}>
          <div className={styles.panelHeading}><div><h2>{copy.accessPolicy.title}</h2><p>{copy.accessPolicy.description}</p></div><span className={styles.requiredBadge}><Icon name="shield-check" size={15} />{isRtl ? "إلزامي" : "Mandatory"}</span></div>
          <div className={styles.roleGrid}>{copy.accessPolicy.roles.map((role) => <article className={styles.roleCard} key={role.role}><div className={styles.roleCardTop}><span className={styles.roleIcon}><Icon name="user-cog" size={17} /></span><StatusPill status="active" label={role.twoFactor} /></div><h3>{role.role}</h3><p>{role.scope}</p><div className={styles.roleFoot}><Icon name="lock" size={14} />{isRtl ? "ضوابط الوصول تُفرض من الخادم عند الربط" : "Access rules must be enforced by the API when connected"}</div></article>)}</div>
        </section>
        <section className={styles.panel + " " + styles.tablePanel}>
          <div className={styles.panelHeading}><div><h2>{isRtl ? "حسابات فريق الإدارة" : "Administration team accounts"}</h2><p>{isRtl ? "معاينة للحسابات والأدوار" : "Preview of staff accounts and roles"}</p></div><span className={styles.countPill}>{filteredRecords.length} {copy.common.records}</span></div>
          <RecordsTable records={filteredRecords} locale={locale} copy={copy} onSelect={setSelectedId} />
        </section>
        {selectedRecord && <section className={styles.detailPanel}>
          <div className={styles.detailTop}><div><span className={styles.eyebrow}>{copy.common.details} · {selectedRecord.id}</span><h2>{selectedRecord.title}</h2><p>{selectedRecord.subtitle}</p></div><button className={styles.iconButtonLight} type="button" onClick={() => setSelectedId(null)} aria-label={copy.common.close}><Icon name="x" size={18} /></button></div>
          <div className={styles.detailFacts}><div><small>{copy.common.owner}</small><strong>{selectedRecord.owner}</strong></div><div><small>{copy.common.updated}</small><strong>{selectedRecord.date}</strong></div><div><small>{copy.common.status}</small><StatusPill status={selectedRecord.status} label={copy.status[selectedRecord.status]} /></div><div><small>{isRtl ? "سياسة المصادقة" : "Authentication policy"}</small><strong>{selectedRecord.value}</strong></div></div>
        </section>}
      </div>
    );
  }

  return (
    <div className={styles.sectionPage}>
      <div className={styles.pageHeading}><div><span className={styles.eyebrow}>{copy.workspace}</span><h1>{page.title}</h1><p>{page.description}</p></div><span className={styles.previewPill}><Icon name="eye" size={14} />{copy.preview}</span></div>
      <section className={styles.panel + " " + styles.tablePanel}>
        <div className={styles.panelHeading}><div><h2>{page.title}</h2><p>{isRtl ? "استخدم البحث وتصفية الحالة لمراجعة السجلات" : "Search and filter the records to review operational items"}</p></div><span className={styles.countPill}>{filteredRecords.length} {copy.common.records}</span></div>
        <div className={styles.tableToolbar}>
          <label className={styles.tableSearch}><Icon name="search" size={16} /><input value={tableQuery} onChange={(event) => setTableQuery(event.target.value)} placeholder={copy.common.search} aria-label={copy.common.search} /></label>
          <label className={styles.statusFilter}><Icon name="filter" size={15} /><select value={statusFilter} onChange={(event) => setStatusFilter(event.target.value)}><option value="all">{copy.common.allStatuses}</option>{statusOptions.map((status) => <option key={status} value={status}>{copy.status[status as AdminStatus]}</option>)}</select><Icon name="chevron-down" size={14} /></label>
          <button className={styles.outlineButton} type="button" onClick={() => { setStatusFilter("all"); setTableQuery(""); setSelectedId(null); }}>{isRtl ? "إعادة ضبط" : "Reset"}</button>
        </div>
        <RecordsTable records={filteredRecords} locale={locale} copy={copy} onSelect={setSelectedId} />
        <div className={styles.tableFooter}><span>{copy.common.showing} {filteredRecords.length} {copy.common.records}</span><span>{isRtl ? "بيانات تجريبية" : "Sample records"}</span></div>
      </section>
      {selectedRecord && <section className={styles.detailPanel}>
        <div className={styles.detailTop}><div><span className={styles.eyebrow}>{copy.common.details} · {selectedRecord.id}</span><h2>{selectedRecord.title}</h2><p>{selectedRecord.subtitle}</p></div><button className={styles.iconButtonLight} type="button" onClick={() => setSelectedId(null)} aria-label={copy.common.close}><Icon name="x" size={18} /></button></div>
        <div className={styles.detailFacts}><div><small>{copy.common.owner}</small><strong>{selectedRecord.owner}</strong></div><div><small>{copy.common.updated}</small><strong>{selectedRecord.date}</strong></div><div><small>{copy.common.status}</small><StatusPill status={selectedRecord.status} label={copy.status[selectedRecord.status]} /></div><div><small>{copy.common.value}</small><strong>{selectedRecord.value ?? "—"}</strong></div></div>
        <div className={styles.detailActions}>{section === "products" && <><button className={styles.primaryButton} type="button" onClick={() => updateRecordStatus("approved") }><Icon name="check" size={16} />{copy.common.approve}</button><button className={styles.outlineButton} type="button" onClick={() => updateRecordStatus("revision")}><Icon name="edit" size={15} />{copy.common.requestRevision}</button></>}{section === "companies" && <><button className={styles.primaryButton} type="button" onClick={() => updateRecordStatus("active")}><Icon name="badge-check" size={16} />{copy.common.approve}</button><button className={styles.outlineButton} type="button" onClick={() => updateRecordStatus("revision")}><Icon name="edit" size={15} />{copy.common.requestRevision}</button></>}{section === "quotations" && <><button className={styles.primaryButton} type="button" onClick={() => updateRecordStatus("progress")}><Icon name="check" size={16} />{copy.common.assign}</button><button className={styles.outlineButton} type="button" onClick={() => setToast(isRtl ? "تم تجهيز طلب المعلومات في المعاينة" : "Information request prepared in preview")}><Icon name="message-square" size={15} />{copy.common.requestInfo}</button></>}{section === "payments" && <button className={styles.outlineButton} type="button" onClick={() => setToast(isRtl ? "تم فتح سجل المطابقة للمعاينة فقط" : "Reconciliation record opened for preview only")}><Icon name="eye" size={15} />{copy.common.review}</button>}</div>
        {["shipments", "returns", "orders", "support", "refunds"].includes(section) && <AdminOperationsActions key={selectedRecord.id} section={section} status={selectedRecord.status} notes={selectedRecord.notes ?? []} ar={isRtl} onApply={(status, note) => {
          setRecords(current => current.map(record => record.id === selectedRecord.id ? { ...record, status, notes: [...(record.notes ?? []), note] } : record));
          setToast(isRtl ? "تم حفظ الإجراء في المعاينة فقط" : "Action saved in preview only");
        }} />}
      </section>}
      {toast && <div className={styles.toast} role="status"><Icon name="check-circle" size={16} />{toast}<button type="button" onClick={() => setToast("")} aria-label={copy.common.close}><Icon name="x" size={14} /></button></div>}
      <section className={styles.noticeBar}><Icon name="info" size={19} /><div><strong>{copy.common.preview}</strong><p>{copy.common.sampleNotice}</p></div></section>
    </div>
  );
}

function RecordsTable({ records, locale, copy, onSelect }: {
  records: AdminRecord[];
  locale: AdminLocale;
  copy: AdminCopy;
  onSelect: (id: string) => void;
}) {
  const isRtl = locale === "ar";
  if (records.length === 0) return <div className={styles.emptyState}><span><Icon name="search" size={22} /></span><strong>{copy.common.noResults}</strong></div>;

  return (
    <div className={styles.tableScroll}>
      <table className={styles.dataTable}>
        <thead><tr><th>{copy.common.reference}</th><th>{copy.common.item}</th><th>{copy.common.owner}</th><th>{copy.common.updated}</th><th>{copy.common.status}</th><th>{copy.common.value}</th><th>{copy.common.actions}</th></tr></thead>
        <tbody>{records.map((record) => <tr key={record.id}>
          <td><span className={styles.referenceCell}>{record.id}</span></td>
          <td><div className={styles.recordCell}><span className={styles.recordGlyph}><Icon name="file-text" size={17} /></span><span><strong>{record.title}</strong><small>{record.subtitle}</small></span></div></td>
          <td className={styles.ownerCell}>{record.owner}</td>
          <td className={styles.dateCell}>{record.date}</td>
          <td><StatusPill status={record.status} label={copy.status[record.status]} /></td>
          <td className={styles.valueCell}>{record.value ?? "—"}</td>
          <td><button className={styles.rowAction} type="button" onClick={() => onSelect(record.id)}><Icon name="eye" size={15} />{isRtl ? "عرض" : "View"}</button></td>
        </tr>)}</tbody>
      </table>
    </div>
  );
}
