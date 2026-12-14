"use client";
import Link from "next/link";
import { useRouter } from "next/navigation";
import { useState } from "react";
import { Icon } from "@souq-smart/ui";
import { adminRecords } from "../data/admin-portal.data";
import type { AdminLocale, AdminRecord } from "../types/admin-portal.types";
import {
  Panel,
  Button,
  Metric,
  Table,
  columnsFor,
  exportRecords,
  type Copy,
  type Translator,
} from "./AdminReferencePrimitives";
import s from "../admin-reference.module.css";

export function Overview({
  locale,
  copy,
  t,
  query,
}: {
  locale: AdminLocale;
  copy: Copy;
  t: Translator;
  query: string;
}) {
  const router = useRouter();
  const d = adminRecords[locale];
  const [period, setPeriod] = useState("all");
  const filter = (rows: readonly AdminRecord[]) =>
    rows.filter(
      (r) =>
        (!query ||
          [r.title, r.id, r.owner].some((x) => x.toLowerCase().includes(query.toLowerCase()))) &&
        (period === "all" || r.date.startsWith("08")),
    );
  const quotes = filter(d.quotations),
    orders = filter(d.orders),
    payments = filter(d.payments),
    returns = filter(d.returns);
  const navigate = (section: string, r: AdminRecord) => {
    router.push(`/${locale}/${section}?record=${encodeURIComponent(r.id)}`);
  };
  const groups = [...new Set(orders.map((r) => r.date))].sort();
  const alerts = [
    {
      label: t("Payment review queue", "قائمة مراجعة المدفوعات"),
      rows: payments.filter((r) => r.status !== "settled"),
      route: "payments",
      icon: "wallet" as const,
    },
    {
      label: t("Unassigned requests", "الطلبات غير المسندة"),
      rows: quotes.filter((r) => r.status === "pending"),
      route: "quotations",
      icon: "file-text" as const,
    },
    {
      label: t("Returns pending", "المرتجعات المعلقة"),
      rows: returns.filter((r) => r.status === "pending"),
      route: "returns",
      icon: "package" as const,
    },
  ];
  return (
    <div className={s.workspace}>
      <div className={s.heading}>
        <div>
          <h1>{t("Operations Overview", "نظرة عامة على العمليات")}</h1>
          <p>
            {t(
              "Monitor platform operations, quotations, orders, payments, and inventory.",
              "راقب عمليات المنصة وعروض الأسعار والطلبات والمدفوعات والمخزون.",
            )}
          </p>
        </div>
        <div className={s.actions}>
          <select
            aria-label={t("Date range", "الفترة")}
            value={period}
            onChange={(e) => setPeriod(e.target.value)}
          >
            <option value="all">{t("All preview dates", "كل تواريخ المعاينة")}</option>
            <option value="latest">{t("8 December", "٨ ديسمبر")}</option>
          </select>
          <Button
            primary
            icon="download"
            onClick={() => exportRecords([...quotes, ...orders, ...payments])}
          >
            {t("Export", "تصدير")}
          </Button>
        </div>
      </div>
      <div className={s.metrics}>
        <Metric
          label={t("New quotation requests", "طلبات عروض جديدة")}
          value={quotes.filter((r) => r.status === "submitted").length}
          icon="file-text"
          note={copy.common.preview}
        />
        <Metric
          label={t("Orders to process", "طلبات للمعالجة")}
          value={orders.filter((r) => r.status === "processing").length}
          icon="package"
          tone="green"
          note={copy.common.preview}
        />
        <Metric
          label={t("Payments pending", "مدفوعات معلقة")}
          value={payments.filter((r) => r.status !== "settled").length}
          icon="credit-card"
          tone="amber"
          note={copy.common.preview}
        />
        <Metric
          label={t("Return requests", "طلبات الإرجاع")}
          value={returns.length}
          icon="arrow-left"
          tone="red"
          note={copy.common.preview}
        />
      </div>
      <div className={s.insight}>
        <Icon name="chart-line" size={26} />
        <strong>{t("Operational Insight", "ملخص العمليات")}</strong>
        <span>{copy.common.sampleNotice}</span>
      </div>
      <div className={s.dashboard}>
        <div className={s.stack}>
          <Panel
            title={t("Recent Quotations", "أحدث عروض الأسعار")}
            action={
              <Link className={s.reference} href={`/${locale}/quotations`}>
                {t("View All Quotations", "عرض الكل")} →
              </Link>
            }
          >
            <Table
              compact
              records={quotes}
              columns={columnsFor("quotations", t, copy)}
              copy={copy}
              t={t}
              onSelect={(r) => navigate("quotations", r)}
            />
          </Panel>
          <Panel
            title={t("Orders Needing Action", "طلبات تحتاج متابعة")}
            action={
              <Link className={s.reference} href={`/${locale}/orders`}>
                {t("View All Orders", "عرض الكل")} →
              </Link>
            }
          >
            <Table
              compact
              records={orders}
              columns={columnsFor("orders", t, copy)}
              copy={copy}
              t={t}
              onSelect={(r) => navigate("orders", r)}
            />
          </Panel>
        </div>
        <div className={s.stack}>
          <Panel title={t("Workload & Alerts", "التنبيهات والمهام")}>
            <div className={s.alertList}>
              {alerts.map((a) => (
                <Link key={a.route} href={`/${locale}/${a.route}`}>
                  <span className={s.metricIcon}>
                    <Icon name={a.icon} size={19} />
                  </span>
                  <strong>{a.label}</strong>
                  <span className={s.counter}>{a.rows.length}</span>
                  <Icon name="chevron-right" size={15} />
                </Link>
              ))}
            </div>
          </Panel>
          <Panel title={t("Daily Order Volume", "حجم الطلبات اليومي")}>
            <div
              className={s.chart}
              role="img"
              aria-label={t(
                "Order counts grouped by preview date",
                "عدد الطلبات حسب تاريخ المعاينة",
              )}
            >
              {groups.map((day) => {
                const n = orders.filter((r) => r.date === day).length;
                return (
                  <div key={day}>
                    <strong>{n}</strong>
                    <span
                      style={{
                        height: `${Math.max(10, (n / Math.max(1, orders.length)) * 120)}px`,
                      }}
                    />
                    <small>{day}</small>
                  </div>
                );
              })}
            </div>
            <div className={s.fact}>
              <span>{t("Total Orders", "إجمالي الطلبات")}</span>
              <strong>{orders.length}</strong>
            </div>
          </Panel>
        </div>
      </div>
    </div>
  );
}
