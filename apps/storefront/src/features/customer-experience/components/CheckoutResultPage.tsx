"use client";

import {
  ArrowLeft,
  ArrowRight,
  Box,
  Check,
  ChevronRight,
  Clock3,
  CreditCard,
  Download,
  FileText,
  Headset,
  Home,
  Info,
  ShieldCheck,
  ShoppingBag,
  Store,
  Truck,
  XCircle,
} from "lucide-react";
import { useLocale, useTranslations } from "next-intl";
import { Link } from "@/i18n/navigation";
import Image from "@/components/media/DemoImage";
import { formatPrice } from "../utils/format-price";
import common from "../customer-experience.module.css";
import styles from "./checkout-result.module.css";

type CheckoutResultStatus = "success" | "pending" | "failed";

// A visual QA fixture only. No order/payment is created by this page.
const referenceOrder = {
  id: "SS1042",
  seller: "Hazer",
  total: 4250,
  quantity: 1,
  date: "Jan 26, 2026, 11:24 AM",
  method: "Credit Card (Visa **** 7812)",
};

export function CheckoutResultPage({
  status,
  referencePreview = false,
}: {
  status: CheckoutResultStatus;
  referencePreview?: boolean;
}) {
  const t = useTranslations("Checkout.results");
  const x = useTranslations("Checkout.confirmation");
  const locale = useLocale();
  const ar = locale === "ar";
  const BackIcon = ar ? ArrowRight : ArrowLeft;
  const NextIcon = ar ? ArrowLeft : ChevronRight;
  if (status !== "success") {
    const Icon = status === "pending" ? Clock3 : XCircle;
    return (
      <main className={common.customerPage}>
        <section className={common.checkoutResultCard}>
          <span
            className={`${common.resultIcon} ${status === "pending" ? common.resultPending : common.resultFailed}`}
          >
            <Icon size={34} />
          </span>
          <span className={common.pageEyebrow}>{t("eyebrow")}</span>
          <h1>{t(`${status}.title`)}</h1>
          <p>{t(`${status}.description`)}</p>
          <div className={common.previewNotice}>
            <CreditCard size={17} />
            {t("previewOnly")}
          </div>
          <div className={common.resultActions}>
            <Link href="/products" className={common.primaryButtonLink}>
              {t("browseProducts")}
            </Link>
            <Link href="/cart" className={common.secondaryButtonLink}>
              <BackIcon size={16} />
              {t("backToCart")}
            </Link>
          </div>
        </section>
      </main>
    );
  }
  const order = referencePreview ? referenceOrder : null;
  const value = (s: string | undefined) => s || x("unavailable");
  const total = order ? formatPrice(order.total, locale) : "—";
  const facts = [
    { label: x("number"), value: value(order?.id), icon: FileText },
    { label: x("amount"), value: total, icon: CreditCard },
    { label: x("company"), value: value(order?.seller), icon: Store },
  ];
  const benefits = [
    { icon: ShieldCheck, title: "secure", copy: "secureCopy" },
    { icon: Truck, title: "fast", copy: "fastCopy" },
    { icon: Box, title: "original", copy: "originalCopy" },
    { icon: Headset, title: "support", copy: "supportCopy" },
  ];
  const rows = [
    [x("number"), value(order?.id)],
    [x("company"), value(order?.seller)],
    [x("method"), value(order?.method)],
    [x("status"), order ? x("paid") : x("notProcessed")],
    [x("amount"), total],
    [x("date"), value(order?.date)],
  ];
  function downloadPreview() {
    if (!order) return;
    const blob = new Blob(
      [
        ["SOUQSMART — DEMO RECEIPT (NOT A TRANSACTION)", ...rows.map((row) => row.join(": "))].join(
          "\\n",
        ),
      ],
      { type: "text/plain;charset=utf-8" },
    );
    const url = URL.createObjectURL(blob);
    const anchor = document.createElement("a");
    anchor.href = url;
    anchor.download = "souqsmart-demo-receipt.txt";
    anchor.click();
    setTimeout(() => URL.revokeObjectURL(url), 1000);
  }
  return (
    <main
      className={styles.page}
      data-visual-qa={referencePreview ? "payment-confirmation" : undefined}
    >
      <nav className={styles.breadcrumb} aria-label={x("breadcrumb")}>
        <Link href="/">
          <Home size={19} />
          {x("home")}
        </Link>
        <NextIcon size={15} />
        <strong>{x("title")}</strong>
      </nav>
      <header className={styles.heading}>
        <h1>{x("title")}</h1>
        <p>{order ? x("referenceSubtitle") : t("success.description")}</p>
      </header>
      <section className={`${styles.panel} ${styles.hero}`}>
        <div className={styles.heroContent}>
          <div className={styles.success}>
            <span className={styles.check}>
              <Check size={43} strokeWidth={3.2} />
            </span>
            <div>
              <h2>{order ? x("successful") : t("success.title")}</h2>
              <p>{order ? x("thanks") : t("previewOnly")}</p>
              {order && <p>{x("processing")}</p>}
            </div>
          </div>
          <dl className={styles.facts}>
            {facts.map(({ label, value, icon: Icon }) => (
              <div key={label}>
                <Icon size={29} />
                <div>
                  <dt>{label}</dt>
                  <dd>{value}</dd>
                </div>
              </div>
            ))}
          </dl>
          <div className={styles.actions}>
            <Link href="/orders" className={styles.primary}>
              <Truck size={24} />
              {order ? x("track") : x("viewOrders")}
            </Link>
            <button
              type="button"
              className={styles.outline}
              disabled={!order}
              onClick={downloadPreview}
            >
              <Download size={23} />
              {x("receipt")}
            </button>
            <Link href="/products" className={styles.outline}>
              <ShoppingBag size={23} />
              {x("continue")}
            </Link>
          </div>
        </div>
        <div className={styles.art}>
          <Image src="/images/checkout/confirmation-parcel.webp" alt="" width={355} height={265} />
        </div>
      </section>
      <div className={styles.summary}>
        <section className={styles.panel}>
          <h2>{x("orderSummary")}</h2>
          <dl className={styles.orderRows}>
            {rows.map(([label, val], i) => (
              <div key={label}>
                <dt>{label}</dt>
                <dd>
                  {i === 3 && order ? (
                    <span className={styles.paid}>
                      <Check size={14} />
                      {val}
                    </span>
                  ) : (
                    val
                  )}
                </dd>
              </div>
            ))}
          </dl>
        </section>
        <section className={styles.panel}>
          <div className={styles.productHeading}>
            <h2>{x("productSummary")}</h2>
            <span>
              {x("total")}: <strong>{total}</strong>
            </span>
          </div>
          {order ? (
            <article className={styles.product}>
              <Image
                src="/images/home/reference/switch.webp"
                alt={x("product")}
                width={100}
                height={90}
              />
              <div>
                <h3>{x("product")}</h3>
                <p>{x("specification")}</p>
                <p>
                  {x("brand")}: {order.seller}
                </p>
              </div>
              <div>
                <small>{x("qty")}</small>
                <b>{order.quantity}</b>
              </div>
              <div>
                <small>{x("price")}</small>
                <b>{total}</b>
              </div>
            </article>
          ) : (
            <p className={styles.empty}>{x("noConfirmedOrder")}</p>
          )}
          <div className={styles.next}>
            <Info size={28} />
            <div>
              <h3>{x("next")}</h3>
              <p>{order ? x("nextCopy") : t("previewOnly")}</p>
            </div>
          </div>
        </section>
      </div>
      <section className={styles.benefits}>
        {benefits.map(({ icon: Icon, title, copy }) => (
          <article className={styles.panel} key={title}>
            <Icon size={33} />
            <div>
              <h3>{x(title)}</h3>
              <p>{x(copy)}</p>
            </div>
          </article>
        ))}
      </section>
    </main>
  );
}
