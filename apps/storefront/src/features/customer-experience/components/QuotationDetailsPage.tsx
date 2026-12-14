"use client";
import { useState } from "react";
import {
  ArrowLeft,
  ArrowRight,
  BedDouble,
  Building2,
  Check,
  ClipboardList,
  Clock,
  Copy,
  ExternalLink,
  Home,
  MapPin,
  Maximize,
  MessageCircle,
  NotebookPen,
  Phone,
  UserRound,
} from "lucide-react";
import { useLocale, useTranslations } from "next-intl";
import Image from "@/components/media/DemoImage";
import { Link } from "@/i18n/navigation";
import { companyDirectory } from "@/features/companies/data/companies.data";
import { quotationDate, type QuotationRecord } from "../data/quotation-records.data";
import { QuoteFacts, QuotePanel } from "./QuotationPanels";
import shell from "../customer-experience.module.css";
import s from "./quotation-records.module.css";

export function QuotationDetailsPage({
  quotation,
  referencePreview = false,
}: {
  quotation: QuotationRecord;
  referencePreview?: boolean;
}) {
  const t = useTranslations("Account.quotations");
  const x = useTranslations("Quotation.final");
  const locale = useLocale();
  const Back = locale === "ar" ? ArrowRight : ArrowLeft;
  const [copyStatus, setCopyStatus] = useState<"idle" | "success" | "failure">("idle");
  const company = companyDirectory.find((item) => quotation.recipients.includes(item.name));
  const name = quotation.recipients.join(", ");
  const status =
    quotation.status === "submitted"
      ? x("awaiting")
      : quotation.status === "needsInformation"
        ? x("needsInformation")
        : t(`statuses.${quotation.status}`);
  async function copySummary() {
    const text = [
      `${x("quotation")} ${quotation.id}`,
      quotation.property,
      name,
      status,
      ...(quotation.roomRequirements ?? []).map((row) => `${row.name}: ${row.description}`),
      quotation.notes,
    ]
      .filter(Boolean)
      .join("\n");
    try {
      await navigator.clipboard.writeText(text);
      setCopyStatus("success");
    } catch {
      setCopyStatus("failure");
    }
  }
  const rows = quotation.roomRequirements ?? [];
  const history = quotation.timeline ?? [
    {
      title: x("recordCreated"),
      time: quotationDate(quotation.createdAt, locale),
      description: t("previewNote"),
    },
  ];
  return (
    <main className={`${shell.customerPage} ${s.screen} ${s.details}`}>
      <header className={s.navyHeader}>
        <Link
          href={`/account/quotations${referencePreview ? "?visualQA=1" : ""}`}
          aria-label={t("title")}
        >
          <Back size={24} />
        </Link>
        <h1>{t("detailsTitle")}</h1>
      </header>
      <div className={s.columns}>
        <div className={s.stack}>
          <section className={s.panel}>
            <header className={s.detailHead}>
              <span className={s.panelIcon}>
                <ClipboardList size={32} />
              </span>
              <div>
                <h2>
                  {x("quotation")} {quotation.id}
                </h2>
                <p>{x("createdOn", { date: quotationDate(quotation.createdAt, locale) })}</p>
              </div>
              <span
                className={s.status}
                data-tone={quotation.status === "offersReceived" ? "green" : "amber"}
              >
                <Clock size={18} />
                {status}
              </span>
            </header>
            <QuoteFacts
              items={[
                {
                  label: x("projectType"),
                  value: quotation.projectType || x("noData"),
                  icon: Home,
                },
                { label: x("location"), value: quotation.location || "—", icon: MapPin },
                {
                  label: x("propertyType"),
                  value: quotation.propertyType || quotation.property || "—",
                  icon: Building2,
                },
                { label: x("area"), value: quotation.area || "—", icon: Maximize },
              ]}
            />
          </section>
          <QuotePanel title={t("requirementsLabel")} subtitle={x("roomsHint")} icon={Home}>
            <div className={s.tableWrap}>
              {rows.length ? (
                <table className={s.table}>
                  <tbody>
                    {rows.map((row) => (
                      <tr key={row.name}>
                        <td>
                          <span className={s.roomName}>
                            <BedDouble size={19} />
                            {row.name}
                          </span>
                        </td>
                        <td>{row.description}</td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              ) : (
                <p className={s.empty}>{t("unavailableDetails")}</p>
              )}
            </div>
          </QuotePanel>
          <QuotePanel title={x("additionalNotes")} icon={NotebookPen}>
            <p>{quotation.notes || x("noData")}</p>
          </QuotePanel>
        </div>
        <div className={s.stack}>
          <QuotePanel title={x("companyContact")} subtitle={x("companyContactHint")}>
            <div className={s.companyLine}>
              <div className={s.logoTile}>
                {quotation.supplierLogo ? (
                  <Image src={quotation.supplierLogo} alt="" width={84} height={54} />
                ) : (
                  name.slice(0, 2) || "—"
                )}
              </div>
              <div>
                <h3>{name || t("noRecipients")}</h3>
                <p>{x("supplier")}</p>
              </div>
              {company && (
                <Link className={s.outline} href={`/companies/${company.slug}`}>
                  {x("viewProfile")}
                  <ExternalLink size={15} />
                </Link>
              )}
              {referencePreview && (
                <button className={s.outline} type="button" disabled title={x("previewOnly")}>
                  {x("viewProfile")}
                  <ExternalLink size={15} />
                </button>
              )}
            </div>
            <div className={s.contactFacts}>
              <QuoteFacts
                items={[
                  {
                    label: x("contactPerson"),
                    value: quotation.contactPerson || "—",
                    icon: UserRound,
                  },
                  { label: x("phone"), value: quotation.phone || "—", icon: Phone },
                ]}
              />
            </div>
          </QuotePanel>
          <QuotePanel title={x("actions")} subtitle={x("actionsHint")}>
            <div className={s.actionPair}>
              <button type="button" className={s.whatsapp} disabled title={x("unverifiedContact")}>
                <MessageCircle size={24} />
                {x("whatsapp")}
              </button>
              <button type="button" className={s.outline} onClick={copySummary}>
                <Copy size={22} />
                {x("copySummary")}
              </button>
            </div>
            {copyStatus !== "idle" && (
              <p role="status">{x(copyStatus === "success" ? "copied" : "copyFailed")}</p>
            )}
            {!referencePreview && <p>{x("unverifiedContact")}</p>}
          </QuotePanel>
          <QuotePanel title={x("timeline")} subtitle={x("timelineHint")} icon={Clock}>
            <ol className={s.timeline}>
              {history.map((event, index) => (
                <li key={index}>
                  <span className={s.timelineDot}>
                    <Check size={16} />
                  </span>
                  <div className={s.timelineBody}>
                    <strong>{event.title}</strong>
                    <small>{event.time}</small>
                    <p>{event.description}</p>
                  </div>
                </li>
              ))}
            </ol>
          </QuotePanel>
        </div>
      </div>
      {!referencePreview && <p>{t("previewNote")}</p>}
    </main>
  );
}
