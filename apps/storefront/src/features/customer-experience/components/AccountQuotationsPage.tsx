"use client";
import { useState } from "react";
import {
  ArrowLeft,
  ArrowRight,
  CalendarDays,
  Check,
  CheckCircle2,
  Eye,
  Info,
  List,
  Pencil,
  Plus,
  Search,
} from "lucide-react";
import { useLocale, useTranslations } from "next-intl";
import Image from "@/components/media/DemoImage";
import { Link } from "@/i18n/navigation";
import {
  normalQuotationRecords,
  quotationDate,
  referenceQuotationRecords,
  type RecordStatus,
} from "../data/quotation-records.data";
import { formatPrice } from "../utils/format-price";
import shell from "../customer-experience.module.css";
import s from "./quotation-records.module.css";

export function AccountQuotationsPage({
  referencePreview = false,
}: {
  referencePreview?: boolean;
}) {
  const t = useTranslations("Account.quotations");
  const x = useTranslations("Quotation.final");
  const locale = useLocale();
  const Next = locale === "ar" ? ArrowLeft : ArrowRight;
  const records = referencePreview ? referenceQuotationRecords : normalQuotationRecords;
  const [filter, setFilter] = useState<RecordStatus | "all">("all");
  const [query, setQuery] = useState("");
  const filters = [
    "all",
    ...(referencePreview
      ? ["submitted", "needsInformation"]
      : ["offersReceived", "waitingForOffers"]),
    "draft",
  ] as (RecordStatus | "all")[];
  const label = (status: RecordStatus | "all") =>
    status === "all"
      ? x("all")
      : status === "submitted"
        ? x("submitted")
        : status === "needsInformation"
          ? x("needsInformation")
          : t(`statuses.${status}`);
  const rows = records.filter(
    (row) =>
      (filter === "all" || row.status === filter) &&
      [row.id, row.property, ...row.recipients]
        .join(" ")
        .toLowerCase()
        .includes(query.trim().toLowerCase()),
  );
  const steps = [
    "basicDetails",
    "productSelection",
    "requirementsNotes",
    "supplierSelection",
    "pricingTerms",
    "review",
    "submit",
  ];
  return (
    <main className={`${shell.customerPage} ${s.screen} ${s.listPage}`}>
      <header className={s.heading}>
        <div>
          <h1>{x("myQuotations")}</h1>
          <p>{x("listHint")}</p>
        </div>
        <Link className={s.primary} href="/quotations/new">
          <Plus size={21} />
          {x("createNew")}
        </Link>
      </header>
      <section className={s.toolbar}>
        <strong>{t("statusLabel")}</strong>
        <div className={s.filters}>
          {filters.map((item) => (
            <button
              key={item}
              type="button"
              aria-pressed={item === filter}
              onClick={() => setFilter(item)}
            >
              {label(item)} (
              {item === "all"
                ? records.length
                : records.filter((row) => row.status === item).length}
              )
            </button>
          ))}
        </div>
        <label className={s.search}>
          <Search size={20} />
          <input
            type="search"
            aria-label={x("search")}
            placeholder={x("search")}
            value={query}
            onChange={(e) => setQuery(e.target.value)}
          />
        </label>
      </section>
      <div className={s.list}>
        {rows.map((row) => {
          const draft = row.status === "draft";
          const submitted = row.status === "submitted" || row.status === "offersReceived";
          const tone = draft ? "blue" : submitted ? "green" : "amber";
          const Icon = draft ? Pencil : submitted ? CheckCircle2 : Info;
          const detailHref = `/account/quotations/${row.id}${referencePreview ? "?visualQA=1" : ""}`;
          return (
            <article key={row.id} className={`${s.record} ${draft ? s.draftRecord : ""}`}>
              <span className={s.recordIcon} data-tone={tone}>
                <Icon size={27} />
              </span>
              {draft ? (
                <>
                  <div className={s.draftBody}>
                    <div className={s.recordTitle}>
                      <h2>{row.id}</h2>
                      <span className={s.status} data-tone={tone}>
                        <Icon size={15} />
                        {label(row.status)}
                      </span>
                    </div>
                    <p>
                      {x("setupProgress")}:{" "}
                      {row.draftStep ? x("stepProgress", { step: row.draftStep }) : x("notSaved")}
                    </p>
                    <div className={s.draftProgress}>
                      {steps.map((step, index) => (
                        <div
                          className={s.progressItem}
                          key={step}
                          data-done={index + 1 < (row.draftStep ?? 1)}
                          data-current={index + 1 === (row.draftStep ?? 1)}
                        >
                          <span>
                            {index + 1 < (row.draftStep ?? 1) ? <Check size={17} /> : index + 1}
                          </span>
                          <small>{x(step)}</small>
                        </div>
                      ))}
                    </div>
                  </div>
                  <Link className={s.primary} href="/quotations/new">
                    <Pencil size={17} />
                    {x(row.draftStep ? "continueDraft" : "createNew")}
                  </Link>
                </>
              ) : (
                <>
                  <div className={s.recordMeta}>
                    <div className={s.recordTitle}>
                      <h2>{row.id}</h2>
                      <span className={s.status} data-tone={tone}>
                        <Icon size={15} />
                        {label(row.status)}
                      </span>
                    </div>
                    <p>
                      {x("supplier")}:{" "}
                      <strong className={s.supplier}>
                        {row.supplierLogo && (
                          <Image src={row.supplierLogo} width={40} height={25} alt="" />
                        )}{" "}
                        {row.recipients.join(", ") || "—"}
                      </strong>
                    </p>
                    <p>
                      <CalendarDays size={17} />
                      {x(submitted ? "submittedDate" : "updatedDate")}:{" "}
                      {quotationDate(row.createdAt, locale)}
                    </p>
                    <p>
                      <List size={17} />
                      {row.itemCount !== undefined
                        ? x("itemCount", { count: row.itemCount })
                        : t("offers", { count: row.offerCount })}
                    </p>
                  </div>
                  <div className={s.thumbnails}>
                    {row.productImages?.map((src, index) => (
                      <div className={s.thumb} key={src}>
                        <Image
                          src={src}
                          alt={x("productPreview", { number: index + 1 })}
                          width={70}
                          height={70}
                        />
                      </div>
                    ))}
                    {row.itemCount !== undefined &&
                      row.itemCount > (row.productImages?.length ?? 0) && (
                        <span className={s.thumb}>
                          +{row.itemCount - (row.productImages?.length ?? 0)}
                        </span>
                      )}
                    {!row.productImages?.length && <p>{row.property || x("noData")}</p>}
                  </div>
                  <div className={s.total}>
                    <span>{x("totalEstimate")}</span>
                    <strong>
                      {row.estimate !== undefined ? formatPrice(row.estimate, locale) : "—"}
                    </strong>
                  </div>
                  <Link href={detailHref} className={submitted ? s.primary : s.outline}>
                    {submitted ? (
                      <>
                        <Eye size={19} />
                        {x("viewRequest")}
                      </>
                    ) : (
                      <>
                        {x("continue")}
                        <Next size={18} />
                      </>
                    )}
                  </Link>
                </>
              )}
            </article>
          );
        })}
        {rows.length === 0 && (
          <div className={`${s.panel} ${s.empty}`}>
            <p>{x("empty")}</p>
          </div>
        )}
      </div>
      {!referencePreview && <p>{t("previewNote")}</p>}
    </main>
  );
}
