"use client";
import { Icon } from "@souq-smart/ui";
import { adminRecords } from "../data/admin-portal.data";
import type { AdminLocale, AdminRecord, AdminSection } from "../types/admin-portal.types";
import {
  Panel,
  Button,
  Badge,
  Field,
  Tabs,
  Metric,
  Table,
  columnsFor,
  exportRecords,
  type Section,
  type Copy,
} from "./AdminReferencePrimitives";
import { Overview } from "./AdminReferenceOverview";
import { Editor, QuotationDetail } from "./AdminReferenceDetails";
import s from "../admin-reference.module.css";

import { useAdminWorkspace } from "./workspace/useAdminWorkspace";
import { AccessSettings } from "./workspace/AccessSettings";
export function isReferenceSection(section: AdminSection): section is Section {
  return [
    "overview",
    "products",
    "companies",
    "quotations",
    "orders",
    "payments",
    "access",
  ].includes(section);
}

export function AdminReferenceWorkspace({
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
  const model = useAdminWorkspace({ section, copy, locale, query, initialRecordId });
  const {
    t,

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
    range,
    setRange,
    setDraftRecord,
    base,
    rows,
    current,
    save,
    changeTab,
  } = model;
  if (section === "overview") return <Overview locale={locale} copy={copy} t={t} query={query} />;
  const titles = {
    products: t("Products & Company Offers", "المنتجات وعروض الشركات"),
    companies: t("Companies & Brands", "الشركات والعلامات"),
    quotations: t("Quotation Requests", "طلبات عروض الأسعار"),
    orders: t("Order Management", "إدارة الطلبات"),
    payments: t("Payments & Refunds", "المدفوعات والاسترداد"),
    access: t("Customers & Access", "العملاء والصلاحيات"),
  };
  const tabLabels =
    section === "products"
      ? [
          t("Products", "المنتجات"),
          t("Variants", "الأنواع"),
          t("Company Offers", "عروض الشركات"),
          t("Compatibility", "التوافق"),
        ]
      : section === "companies"
        ? [t("Companies", "الشركات"), t("Brands", "العلامات"), t("Service Areas", "مناطق الخدمة")]
        : section === "payments"
          ? [
              t("Payments", "المدفوعات"),
              t("Manual Review", "المراجعة اليدوية"),
              t("Refunds", "الاسترداد"),
            ]
          : section === "access"
            ? [
                t("Customers", "العملاء"),
                t("Company Staff", "موظفو الشركات"),
                t("Roles & Permissions", "الأدوار والصلاحيات"),
              ]
            : [];
  const missingTab = (section === "products" || section === "companies") && tab > 0;
  const customerTab = section === "access" && tab === 0;
  const roleTab = section === "access" && tab === 2;
  const editAllowed = !missingTab && !roleTab;
  const titleBox = (
    <div className={s.heading} data-navy={section === "products" || section === "access"}>
      <div>
        <h1>{titles[section]}</h1>
        <p>{copy.pages[section].description}</p>
      </div>
      <div className={s.actions}>
        {["products", "companies", "access"].includes(section) && editAllowed && !customerTab && (
          <Button
            primary
            icon="plus"
            onClick={() => {
              const id = `DRAFT-${Date.now()}`;
              const draft: AdminRecord = {
                id,
                title: "",
                subtitle: "",
                owner: "",
                date: new Date().toLocaleDateString(locale),
                status: "draft",
              };
              setDraftRecord(draft);
              setSelected(id);
            }}
          >
            {t("Add draft", "إضافة مسودة")}
          </Button>
        )}
        {section === "products" && (
          <Button icon="download" onClick={() => exportRecords(rows)}>
            {t("Export", "تصدير")}
          </Button>
        )}
      </div>
    </div>
  );
  const filters = (
    <div className={s.filters}>
      <Field label={t("Status", "الحالة")}>
        <select value={status} onChange={(e) => setStatus(e.target.value)}>
          <option value="all">{copy.common.allStatuses}</option>
          {[...new Set(base.map((r) => r.status))].map((st) => (
            <option key={st} value={st}>
              {copy.status[st]}
            </option>
          ))}
        </select>
      </Field>
      <Field label={t("Company", "الشركة")}>
        <select value={owner} onChange={(e) => setOwner(e.target.value)}>
          <option value="all">{t("All Companies", "كل الشركات")}</option>
          {[...new Set(base.map((r) => r.owner))].map((x) => (
            <option key={x}>{x}</option>
          ))}
        </select>
      </Field>
      <Field label={t("Date Range", "الفترة")}>
        <select value={range} onChange={(e) => setRange(e.target.value)}>
          <option value="all">{t("All dates", "كل التواريخ")}</option>
          <option value="latest">{t("8 December", "٨ ديسمبر")}</option>
        </select>
      </Field>
      <div className={s.filterSearch}>
        <label className={s.search}>
          <Icon name="search" size={16} />
          <input
            value={search}
            onChange={(e) => setSearch(e.target.value)}
            placeholder={copy.common.search}
            aria-label={copy.common.search}
          />
        </label>
        <Button
          onClick={() => {
            setSearch("");
            setStatus("all");
            setOwner("all");
            setRange("all");
          }}
        >
          {t("Reset", "إعادة ضبط")}
        </Button>
      </div>
    </div>
  );
  const table = customerTab ? (
    <Panel title={t("Customers", "العملاء")}>
      <div className={s.tableScroll}>
        <table className={s.table}>
          <thead>
            <tr>
              <th>{t("Customer Name", "اسم العميل")}</th>
              <th>{t("Order", "الطلب")}</th>
              <th>{copy.common.status}</th>
            </tr>
          </thead>
          <tbody>
            {adminRecords[locale].orders
              .filter((r) =>
                [query, search].every((v) => r.title.toLowerCase().includes(v.toLowerCase())),
              )
              .map((r) => (
                <tr key={r.id}>
                  <td>{r.title}</td>
                  <td className={s.reference}>{r.id}</td>
                  <td>
                    <Badge status={r.status} copy={copy} />
                  </td>
                </tr>
              ))}
          </tbody>
        </table>
      </div>
      <p className={s.muted}>
        {t(
          "Customer names from existing sample orders; no independent customer database is connected.",
          "أسماء العملاء من الطلبات التجريبية؛ لا توجد قاعدة عملاء مستقلة متصلة.",
        )}
      </p>
    </Panel>
  ) : (
    <Panel
      title={`${titles[section]} (${rows.length})`}
      action={
        <Button icon="download" onClick={() => exportRecords(rows)}>
          {t("Export", "تصدير")}
        </Button>
      }
    >
      {filters}
      <Table
        records={rows}
        columns={columnsFor(section, t, copy)}
        selected={selected}
        onSelect={(r) => {
          setSelected(r.id);
          setDraftRecord(null);
        }}
        copy={copy}
        t={t}
      />
    </Panel>
  );
  return (
    <div className={s.workspace} data-section={section}>
      {section !== "products" && titleBox}
      {tabLabels.length > 0 && section !== "products" && (
        <Tabs items={tabLabels} active={tab} onChange={changeTab} />
      )}
      {(section === "orders" || section === "payments") && (
        <div className={s.metrics}>
          <Metric
            label={
              section === "orders"
                ? t("Total Orders", "إجمالي الطلبات")
                : t("Transactions", "المعاملات")
            }
            value={base.length}
            icon="shopping-bag"
            note={copy.common.preview}
          />
          <Metric
            label={t("Pending", "قيد المراجعة")}
            value={base.filter((r) => r.status === "pending" || r.status === "processing").length}
            icon="clock"
            tone="amber"
            note={copy.common.preview}
          />
          <Metric
            label={t("Completed", "مكتملة")}
            value={base.filter((r) => ["settled", "delivered"].includes(r.status)).length}
            icon="check-circle"
            tone="green"
            note={copy.common.preview}
          />
        </div>
      )}
      <div className={s.split} data-open={!!current && editAllowed && section !== "quotations"}>
        <div className={s.stack}>
          {section === "products" && (
            <>
              {titleBox}
              <Tabs items={tabLabels} active={tab} onChange={changeTab} />
            </>
          )}
          {missingTab ? (
            <Panel title={tabLabels[tab]}>
              <p className={s.empty}>
                {t(
                  "No records are available for this category in the supplied preview.",
                  "لا توجد سجلات لهذه الفئة في المعاينة الحالية.",
                )}
              </p>
            </Panel>
          ) : roleTab ? (
            <Panel title={copy.accessPolicy.title}>
              <div className={s.stack}>
                {copy.accessPolicy.roles.map((r) => (
                  <div className={s.fact} key={r.role}>
                    <strong>{r.role}</strong>
                    <span>{r.scope}</span>
                    <small>{r.twoFactor}</small>
                  </div>
                ))}
              </div>
            </Panel>
          ) : (
            table
          )}
        </div>
        {current && editAllowed && section !== "quotations" && (
          <Editor
            key={current.id}
            section={section}
            record={current}
            copy={copy}
            t={t}
            onClose={() => {
              setSelected(null);
              setDraftRecord(null);
            }}
            onSave={save}
          />
        )}
      </div>
      {section === "quotations" && current && (
        <QuotationDetail key={current.id} record={current} copy={copy} t={t} onSave={save} />
      )}
      {section === "access" && <AccessSettings model={model} />}
      {notice && (
        <p className={s.info} role="status">
          {notice}
        </p>
      )}
      <small className={s.previewNote}>{copy.common.sampleNotice}</small>
    </div>
  );
}
