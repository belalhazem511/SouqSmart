"use client";

import { useMemo, useState, type FormEvent } from "react";
import { Icon } from "@souq-smart/ui";
import { companyRecords, getCompanySectionTitle, getCompanyCopy } from "../data/company-portal.data";
import type { CompanyLocale, CompanyRecord, CompanyResourceSection, CompanySection, CompanyStatus } from "../types/company-portal.types";
import { CompanyOperationsActions } from "./CompanyOperationsActions";
import styles from "../company-portal.module.css";

type CompanyCopy = ReturnType<typeof getCompanyCopy>;

type CompanySectionContentProps = {
  locale: CompanyLocale;
  section: CompanySection;
  copy: CompanyCopy;
  query: string;
};

const chartHeights = [34, 49, 43, 61, 73, 68, 86];

function StatusPill({ status, label }: { status: CompanyStatus; label: string }) {
  return <span className={`${styles.statusPill} ${styles[`status_${status}`]}`}>{label}</span>;
}

function StatCard({ icon, label, value, delta, note, index }: {
  icon: "file-text" | "shopping-bag" | "package" | "alert-circle";
  label: string;
  value: string;
  delta: string;
  note: string;
  index: number;
}) {
  return (
    <article className={styles.statCard} style={{ animationDelay: `${index * 45}ms` }}>
      <div className={styles.statTop}><span className={styles.statIcon}><Icon name={icon} size={19} /></span><span className={index === 3 ? styles.statWarning : styles.statDelta}>{delta}</span></div>
      <div className={styles.statValue}>{value}</div>
      <div className={styles.statLabel}>{label}</div>
      <div className={styles.statNote}>{note}</div>
    </article>
  );
}

export function CompanySectionContent({ locale, section, copy, query }: CompanySectionContentProps) {
  const isRtl = locale === "ar";
  const page = getCompanySectionTitle(locale, section);
  const [records, setRecords] = useState<CompanyRecord[]>(() =>
    section === "overview" ? [] : [...companyRecords[locale][section as CompanyResourceSection]],
  );
  const [statusFilter, setStatusFilter] = useState("all");
  const [tableQuery, setTableQuery] = useState("");
  const [selectedId, setSelectedId] = useState<string | null>(null);
  const [toast, setToast] = useState("");
  const [createOpen, setCreateOpen] = useState(false);
  const [newTitle, setNewTitle] = useState("");
  const [newValue, setNewValue] = useState("");
  const [stockDraft, setStockDraft] = useState("24");
  const [sellingActive, setSellingActive] = useState(true);
  const [publicName, setPublicName] = useState<string>(copy.profile.publicName);
  const [email, setEmail] = useState<string>(copy.profile.email);
  const [phone, setPhone] = useState<string>(copy.profile.phone);
  const [address, setAddress] = useState<string>(copy.profile.address);
  const filteredRecords = useMemo(() => records.filter((record) => {
    const searchableValues = [record.id, record.title, record.subtitle, record.customer].map((value) => value.toLocaleLowerCase());
    const globalSearch = query.trim().toLocaleLowerCase();
    const localSearch = tableQuery.trim().toLocaleLowerCase();
    const matchesGlobal = !globalSearch || searchableValues.some((value) => value.includes(globalSearch));
    const matchesLocal = !localSearch || searchableValues.some((value) => value.includes(localSearch));
    const matchesStatus = statusFilter === "all" || record.status === statusFilter;
    return matchesGlobal && matchesLocal && matchesStatus;
  }), [records, query, tableQuery, statusFilter]);
  const selectedRecord = records.find((record) => record.id === selectedId) ?? null;
  const statusOptions = Array.from(new Set(records.map((record) => record.status)));

  function selectRecord(record: CompanyRecord) {
    setSelectedId(record.id);
    const stock = record.value?.match(/(\d+)\s*(?:units?|قطعة|قطع)/i)?.[1];
    setStockDraft(stock ?? "");
  }

  function updateRecordStatus(nextStatus: CompanyStatus) {
    if (!selectedRecord) return;
    setRecords((current) => current.map((record) => record.id === selectedRecord.id ? { ...record, status: nextStatus } : record));
    setToast(isRtl ? "تم تحديث الحالة في المعاينة المحلية" : "Status updated in the local preview");
  }

  function createLocalRecord(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    const cleanTitle = newTitle.trim();
    if (!cleanTitle) return;
    const prefix = section === "offers" ? "OF" : section === "support" ? "TK" : "PO";
    const nextRecord: CompanyRecord = {
      id: `${prefix}-${crypto.randomUUID().slice(0, 8)}`,
      title: cleanTitle,
      subtitle: isRtl ? "تمت إضافته إلى بيانات المعاينة" : "Added to preview data",
      customer: copy.companyName,
      date: isRtl ? "08 ديسمبر 2026" : "08 Dec 2026",
      status: "draft",
      value: newValue.trim() || (isRtl ? "لم تُحدد قيمة" : "Value not set"),
    };
    setRecords((current) => [nextRecord, ...current]);
    setSelectedId(nextRecord.id);
    setCreateOpen(false);
    setNewTitle("");
    setNewValue("");
    setToast(isRtl ? "تمت إضافة سجل تجريبي محليًا فقط" : "A sample record was added locally only");
  }

  if (section === "overview") {
    return (
      <div className={styles.sectionPage}>
        <div className={styles.pageHeading}><div><span className={styles.eyebrow}>{copy.workspace}</span><h1>{page.title}</h1><p>{page.description}</p></div><span className={styles.previewPill}><Icon name="eye" size={14} />{copy.preview}</span></div>
        <div className={styles.statsGrid}>
          {copy.stats.map((stat, index) => <StatCard key={stat.label} icon={(["file-text", "shopping-bag", "package", "alert-circle"] as const)[index]} {...stat} index={index} />)}
        </div>
        <div className={styles.dashboardGrid}>
          <section className={`${styles.panel} ${styles.chartPanel}`}>
            <div className={styles.panelHeading}><div><h2>{copy.chartTitle}</h2><p>{copy.chartSubtitle}</p></div><span className={styles.selectLike}><Icon name="calendar" size={15} />{isRtl ? "آخر 7 أشهر" : "Last 7 months"}<Icon name="chevron-down" size={14} /></span></div>
            <div className={styles.chartLegend}><span><i />{copy.chartLegend}</span><strong>128 <small>+9.4%</small></strong></div>
            <div className={styles.barChart} role="img" aria-label={copy.chartSubtitle}>
              {chartHeights.map((height, index) => <div className={styles.barGroup} key={copy.months[index]}><div className={styles.barTrack}><span className={styles.barFill} style={{ height: `${height}%` }} /></div><small>{copy.months[index]}</small></div>)}
            </div>
          </section>
          <section className={`${styles.panel} ${styles.activityPanel}`}>
            <div className={styles.panelHeading}><div><h2>{copy.attentionTitle}</h2><p>{isRtl ? "أحدث الفرص والتنبيهات التشغيلية" : "Latest opportunities and operational alerts"}</p></div><span className={styles.panelIcon}><Icon name="activity" size={18} /></span></div>
            <div className={styles.activityList}>{copy.attention.map((item) => <article className={styles.activityItem} key={item.title}><span className={`${styles.activityMarker} ${styles[`activity_${item.tone}`]}`} /><div><strong>{item.title}</strong><p>{item.detail}</p><small>{item.time}</small></div></article>)}</div>
            <div className={styles.activityFoot}><span>{isRtl ? "كل البيانات المعروضة تجريبية" : "All displayed activity is sample data"}</span><Icon name="arrow-up-right" size={15} /></div>
          </section>
        </div>
        <section className={styles.sellingStatusCard}>
          <span className={styles.sellingStatusIcon}><Icon name="store" size={19} /></span>
          <div><strong>{isRtl ? "حالة استقبال المبيعات" : "Selling availability"}</strong><p>{sellingActive ? (isRtl ? "الشركة تستقبل طلبات بيع جديدة في هذه المعاينة." : "The company is accepting new sales in this preview.") : (isRtl ? "تم إيقاف استقبال مبيعات جديدة في هذه المعاينة." : "New sales are paused in this preview.")}</p></div>
          <button className={sellingActive ? styles.pauseButton : styles.resumeButton} type="button" onClick={() => { setSellingActive((active) => !active); setToast(isRtl ? "تم تحديث حالة البيع في المعاينة فقط" : "Selling status changed in preview only"); }}><Icon name={sellingActive ? "pause" : "check"} size={15} />{sellingActive ? copy.profile.pauseSales : copy.profile.resumeSales}</button>
        </section>
        <section className={styles.noticeBar}><Icon name="info" size={19} /><div><strong>{copy.common.preview}</strong><p>{copy.common.sampleNotice}</p></div></section>
        {toast && <Toast message={toast} onClose={() => setToast("")} closeLabel={copy.common.close} />}
      </div>
    );
  }

  if (section === "installation") {
    return (
      <div className={styles.sectionPage}>
        <div className={styles.pageHeading}><div><span className={styles.eyebrow}>{copy.workspace}</span><h1>{page.title}</h1><p>{page.description}</p></div><span className={styles.previewPill}><Icon name="eye" size={14} />{copy.preview}</span></div>
        <section className={styles.installGate}>
          <div className={styles.installGateIcon}><Icon name="shield-check" size={25} /></div>
          <div className={styles.installGateCopy}><span className={styles.gateBadge}><Icon name="lock" size={13} />{copy.profile.installState}</span><h2>{copy.installGate.title}</h2><p>{copy.installGate.description}</p></div>
          <div className={styles.gateChecklist}>{copy.installGate.items.map((item, index) => <div key={item}><span>{String(index + 1).padStart(2, "0")}</span>{item}</div>)}</div>
        </section>
        <section className={`${styles.panel} ${styles.tablePanel}`}>
          <div className={styles.panelHeading}><div><h2>{isRtl ? "طلبات التركيب التوضيحية" : "Illustrative installation requests"}</h2><p>{isRtl ? "للعرض فقط، لا يمكن جدولة أو تنفيذ أي مهمة قبل اعتماد مقدم الخدمة." : "Read-only examples. Scheduling and fulfillment remain unavailable until provider approval."}</p></div><StatusPill status="paused" label={copy.profile.installState} /></div>
          <RecordsTable records={filteredRecords} locale={locale} copy={copy} onSelect={selectRecord} />
        </section>
        <section className={styles.noticeBar}><Icon name="info" size={19} /><div><strong>{copy.common.preview}</strong><p>{copy.common.sampleNotice}</p></div></section>
      </div>
    );
  }

  if (section === "profile") {
    return (
      <div className={styles.sectionPage}>
        <div className={styles.pageHeading}><div><span className={styles.eyebrow}>{copy.workspace}</span><h1>{page.title}</h1><p>{page.description}</p></div><span className={styles.previewPill}><Icon name="eye" size={14} />{copy.preview}</span></div>
        <div className={styles.profileLayout}>
          <section className={styles.panel}>
            <div className={styles.panelHeading}><div><h2>{copy.profile.generalTitle}</h2><p>{copy.profile.generalDescription}</p></div><span className={styles.panelIcon}><Icon name="building-2" size={18} /></span></div>
            <form className={styles.profileForm} onSubmit={(event) => { event.preventDefault(); setToast(isRtl ? "تم حفظ بيانات الملف في المعاينة المحلية" : "Profile changes saved in the local preview"); }}>
              <label><span>{isRtl ? "اسم العرض" : "Public company name"}</span><input value={publicName} onChange={(event) => setPublicName(event.target.value)} /></label>
              <div className={styles.formTwoColumns}><label><span>{isRtl ? "البريد الإلكتروني" : "Email address"}</span><input type="email" value={email} onChange={(event) => setEmail(event.target.value)} /></label><label><span>{isRtl ? "رقم الهاتف" : "Phone number"}</span><input value={phone} onChange={(event) => setPhone(event.target.value)} /></label></div>
              <label><span>{isRtl ? "العنوان" : "Company address"}</span><input value={address} onChange={(event) => setAddress(event.target.value)} /></label>
              <div className={styles.formFoot}><span>{isRtl ? "التعديلات العامة لا تغيّر البيانات القانونية." : "General edits do not change legal identity details."}</span><button className={styles.primaryButton} type="submit"><Icon name="save" size={15} />{copy.common.save}</button></div>
            </form>
          </section>
          <section className={styles.panel}>
            <div className={styles.panelHeading}><div><h2>{copy.profile.legalTitle}</h2><p>{copy.profile.legalDescription}</p></div><span className={styles.reviewBadge}><Icon name="file-check" size={14} />{isRtl ? "تحتاج مراجعة" : "Review required"}</span></div>
            <div className={styles.legalFacts}><div><small>{isRtl ? "الاسم القانوني" : "Legal company name"}</small><strong>{copy.profile.legalName}</strong></div><div><small>{isRtl ? "الرقم الضريبي" : "Tax ID"}</small><strong>{copy.profile.taxId}</strong></div><div><small>{isRtl ? "حالة الاعتماد" : "Verification status"}</small><StatusPill status="active" label={isRtl ? "بائع معتمد" : "Seller approved"} /></div></div>
            <button className={styles.outlineButton} type="button" onClick={() => setToast(isRtl ? "تم تجهيز طلب تغيير قانوني للمراجعة في المعاينة" : "Legal change request prepared in preview")}><Icon name="file-text" size={15} />{isRtl ? "طلب تعديل البيانات القانونية" : "Request legal information change"}</button>
            <div className={styles.brandManagement}>
              <div><strong>{isRtl ? "العلامات التجارية المعتمدة" : "Approved brands"}</strong><small>{isRtl ? "اختر من العلامات المعتمدة أو اطلب إضافة علامة جديدة." : "Use approved brands or prepare a request for a new brand."}</small></div>
              <div className={styles.brandChipList}>{copy.profile.supportedBrands.map((brand) => <span className={styles.brandChip} key={brand}>{brand}<Icon name="badge-check" size={12} /></span>)}</div>
              <div><strong>{isRtl ? "أنشطة الشركة" : "Company activities"}</strong><div className={styles.brandChipList}>{copy.profile.companyActivities.map((activity) => <span className={styles.activityChip} key={activity}>{activity}</span>)}</div></div>
              <button className={styles.outlineButton} type="button" onClick={() => setToast(isRtl ? "تم تجهيز طلب إضافة علامة تجارية في المعاينة فقط" : "Brand addition request prepared in preview only")}><Icon name="plus" size={14} />{isRtl ? "طلب إضافة علامة" : "Request a brand"}</button>
            </div>
          </section>
          <section className={`${styles.panel} ${styles.profileWidePanel}`}>
            <div className={styles.panelHeading}><div><h2>{copy.profile.sellingTitle}</h2><p>{copy.profile.sellingDescription}</p></div><StatusPill status={sellingActive ? "active" : "paused"} label={sellingActive ? copy.status.active : copy.status.paused} /></div>
            <div className={styles.sellingControl}><span className={styles.sellingControlIcon}><Icon name="store" size={18} /></span><div><strong>{sellingActive ? (isRtl ? "البيع مفعّل" : "Selling is active") : (isRtl ? "البيع متوقف مؤقتًا" : "Selling is paused")}</strong><small>{isRtl ? "هذا التغيير محلي داخل المعاينة فقط." : "This change is local to the preview only."}</small></div><button className={sellingActive ? styles.pauseButton : styles.resumeButton} type="button" onClick={() => { setSellingActive((active) => !active); setToast(isRtl ? "تم تحديث حالة البيع في المعاينة فقط" : "Selling status changed in preview only"); }}>{sellingActive ? copy.profile.pauseSales : copy.profile.resumeSales}</button></div>
          </section>
          <section className={`${styles.panel} ${styles.profileWidePanel}`}>
            <div className={styles.panelHeading}><div><h2>{copy.profile.installTitle}</h2><p>{copy.profile.installDescription}</p></div><StatusPill status="paused" label={copy.profile.installState} /></div>
            <div className={styles.installationInfo}><Icon name="shield-check" size={19} /><span>{isRtl ? "لا يمكن تفعيل خدمات التركيب من إعدادات البائع العامة. يلزم اعتماد منفصل لمقدم الخدمة." : "Installation cannot be enabled from general seller settings. Separate service-provider approval is required."}</span></div>
          </section>
        </div>
        {toast && <Toast message={toast} onClose={() => setToast("")} closeLabel={copy.common.close} />}
      </div>
    );
  }

  const createLabel = section === "offers" ? (isRtl ? "إنشاء مسودة عرض" : "Create offer draft") : section === "products" ? (isRtl ? "إضافة عرض منتج" : "Add seller offer") : section === "support" ? (isRtl ? "تذكرة جديدة" : "New ticket") : "";
  const canCreate = section === "offers" || section === "products" || section === "support";

  return (
    <div className={styles.sectionPage}>
      <div className={styles.pageHeading}><div><span className={styles.eyebrow}>{copy.workspace}</span><h1>{page.title}</h1><p>{page.description}</p></div><span className={styles.previewPill}><Icon name="eye" size={14} />{copy.preview}</span></div>
      <section className={`${styles.panel} ${styles.tablePanel}`}>
        <div className={styles.panelHeading}><div><h2>{page.title}</h2><p>{isRtl ? "استخدم البحث وتصفية الحالة لمراجعة السجلات" : "Search and filter your records to review current activity"}</p></div><span className={styles.countPill}>{filteredRecords.length} {copy.common.records}</span></div>
        <div className={styles.tableToolbar}>
          <label className={styles.tableSearch}><Icon name="search" size={16} /><input value={tableQuery} onChange={(event) => setTableQuery(event.target.value)} placeholder={copy.common.search} aria-label={copy.common.search} /></label>
          <label className={styles.statusFilter}><Icon name="filter" size={15} /><select value={statusFilter} onChange={(event) => setStatusFilter(event.target.value)}><option value="all">{copy.common.allStatuses}</option>{statusOptions.map((status) => <option key={status} value={status}>{copy.status[status as CompanyStatus]}</option>)}</select><Icon name="chevron-down" size={14} /></label>
          <button className={styles.outlineButton} type="button" onClick={() => { setStatusFilter("all"); setTableQuery(""); setSelectedId(null); }}>{isRtl ? "إعادة ضبط" : "Reset"}</button>
          {canCreate && <button className={styles.primaryButton} type="button" onClick={() => setCreateOpen((open) => !open)}><Icon name="plus" size={15} />{createLabel}</button>}
        </div>
        {createOpen && <form className={styles.createForm} onSubmit={createLocalRecord}><label><span>{section === "support" ? (isRtl ? "عنوان التذكرة" : "Ticket title") : (isRtl ? "اسم العنصر" : "Item name")}</span><input required value={newTitle} onChange={(event) => setNewTitle(event.target.value)} placeholder={isRtl ? "اكتب عنوانًا واضحًا" : "Enter a clear title"} /></label><label><span>{section === "support" ? (isRtl ? "نوع الطلب" : "Request type") : (isRtl ? "قيمة توضيحية" : "Preview value")}</span><input value={newValue} onChange={(event) => setNewValue(event.target.value)} placeholder={section === "support" ? (isRtl ? "مثال: استفسار عن الطلب" : "e.g. Order question") : (isRtl ? "مثال: 1,450 ج.م · 10 قطع" : "e.g. EGP 1,450 · 10 units")} /></label><div><button className={styles.primaryButton} type="submit"><Icon name="save" size={15} />{copy.common.draft}</button><button className={styles.outlineButton} type="button" onClick={() => setCreateOpen(false)}>{copy.common.cancel}</button></div></form>}
        <RecordsTable records={filteredRecords} locale={locale} copy={copy} onSelect={selectRecord} />
        <div className={styles.tableFooter}><span>{copy.common.showing} {filteredRecords.length} {copy.common.records}</span><span>{isRtl ? "بيانات تجريبية" : "Sample records"}</span></div>
      </section>

      {selectedRecord && <section className={styles.detailPanel}>
        <div className={styles.detailTop}><div><span className={styles.eyebrow}>{copy.common.reference} · {selectedRecord.id}</span><h2>{selectedRecord.title}</h2><p>{selectedRecord.subtitle}</p></div><button className={styles.iconButtonLight} type="button" onClick={() => setSelectedId(null)} aria-label={copy.common.close}><Icon name="x" size={18} /></button></div>
        <div className={styles.detailFacts}><div><small>{copy.common.customer}</small><strong>{selectedRecord.customer}</strong></div><div><small>{copy.common.date}</small><strong>{selectedRecord.date}</strong></div><div><small>{copy.common.status}</small><StatusPill status={selectedRecord.status} label={copy.status[selectedRecord.status]} /></div><div><small>{copy.common.value}</small><strong>{selectedRecord.value ?? "—"}</strong></div></div>
        <div className={styles.detailActions}>
          {section === "requests" && <><button className={styles.primaryButton} type="button" onClick={() => updateRecordStatus("progress")}><Icon name="file-text" size={15} />{isRtl ? "بدء تجهيز العرض" : "Prepare offer"}</button><button className={styles.outlineButton} type="button" onClick={() => setToast(isRtl ? "تم تجهيز استفسار في المعاينة فقط" : "Clarification request prepared in preview only")}><Icon name="message-square" size={15} />{isRtl ? "طلب توضيح" : "Ask for information"}</button></>}
          {section === "offers" && <button className={styles.primaryButton} type="button" onClick={() => updateRecordStatus("submitted")}><Icon name="send" size={15} />{isRtl ? "تحديد كمرسل في المعاينة" : "Mark as sent in preview"}</button>}
          
          {section === "products" && <div className={styles.stockEditor}><label><span>{isRtl ? "الكمية المتاحة" : "Available stock"}</span><input type="number" min="0" max="99999" value={stockDraft} onChange={(event) => setStockDraft(event.target.value)} /></label><button className={styles.primaryButton} type="button" disabled={!/^\d+$/.test(stockDraft) || Number(stockDraft) > 99999} onClick={() => { setRecords((current) => current.map((record) => record.id === selectedRecord.id ? { ...record, value: `${record.value?.split("·")[0]?.trim() ?? ""} · ${stockDraft} ${isRtl ? "قطعة" : "units"}`, status: Number(stockDraft) === 0 ? "paused" : "active" } : record)); setToast(isRtl ? "تم تحديث المخزون في المعاينة فقط" : "Stock updated in preview only"); }}><Icon name="save" size={15} />{isRtl ? "حفظ المخزون" : "Save stock"}</button></div>}
          
        </div>
        {["shipments", "returns", "orders", "support"].includes(section) && <CompanyOperationsActions key={selectedRecord.id} section={section} status={selectedRecord.status} notes={selectedRecord.notes ?? []} ar={isRtl} onApply={(status, note) => {
          setRecords(current => current.map(record => record.id === selectedRecord.id ? { ...record, status, notes: [...(record.notes ?? []), note] } : record));
          setToast(isRtl ? "تم حفظ الإجراء في المعاينة فقط" : "Action saved in preview only");
        }} />}
      </section>}
      {toast && <Toast message={toast} onClose={() => setToast("")} closeLabel={copy.common.close} />}
      <section className={styles.noticeBar}><Icon name="info" size={19} /><div><strong>{copy.common.preview}</strong><p>{copy.common.sampleNotice}</p></div></section>
    </div>
  );
}

function RecordsTable({ records, locale, copy, onSelect }: {
  records: CompanyRecord[];
  locale: CompanyLocale;
  copy: CompanyCopy;
  onSelect: (record: CompanyRecord) => void;
}) {
  const isRtl = locale === "ar";
  if (records.length === 0) return <div className={styles.emptyState}><span><Icon name="search" size={22} /></span><strong>{copy.common.noResults}</strong></div>;
  return (
    <div className={styles.tableScroll}>
      <table className={styles.dataTable}>
        <thead><tr><th>{copy.common.reference}</th><th>{copy.common.item}</th><th>{copy.common.customer}</th><th>{copy.common.date}</th><th>{copy.common.status}</th><th>{copy.common.value}</th><th>{copy.common.actions}</th></tr></thead>
        <tbody>{records.map((record) => <tr key={record.id}>
          <td><span className={styles.referenceCell}>{record.id}</span></td>
          <td><div className={styles.recordCell}><span className={styles.recordGlyph}><Icon name="file-text" size={17} /></span><span><strong>{record.title}</strong><small>{record.subtitle}</small></span></div></td>
          <td className={styles.ownerCell}>{record.customer}</td>
          <td className={styles.dateCell}>{record.date}</td>
          <td><StatusPill status={record.status} label={copy.status[record.status]} /></td>
          <td className={styles.valueCell}>{record.value ?? "—"}</td>
          <td><button className={styles.rowAction} type="button" onClick={() => onSelect(record)}><Icon name="eye" size={15} />{isRtl ? "عرض" : "View"}</button></td>
        </tr>)}</tbody>
      </table>
    </div>
  );
}

function Toast({ message, onClose, closeLabel }: { message: string; onClose: () => void; closeLabel: string }) {
  return <div className={styles.toast} role="status"><Icon name="check-circle" size={16} />{message}<button type="button" onClick={onClose} aria-label={closeLabel}><Icon name="x" size={14} /></button></div>;
}
