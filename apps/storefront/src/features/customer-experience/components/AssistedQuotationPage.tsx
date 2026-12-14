"use client";

import { useState, type FormEvent } from "react";
import {
  ArrowLeft,
  ArrowRight,
  CheckCircle2,
  Headphones,
  Layers3,
  MessageCircle,
  ShieldCheck,
  Zap,
} from "lucide-react";
import { useLocale, useTranslations } from "next-intl";
import { Link } from "@/i18n/navigation";
import Image from "@/components/media/DemoImage";
import { companyDirectory } from "@/features/companies/data/companies.data";
import styles from "./assisted-quotation.module.css";

export function AssistedQuotationPage() {
  const t = useTranslations("AssistedQuotation");
  const locale = useLocale();
  const Chevron = locale === "ar" ? ArrowLeft : ArrowRight;
  const [details, setDetails] = useState("");
  const [prepared, setPrepared] = useState(false);
  function prepare(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    setPrepared(true);
  }
  return (
    <main className={styles.page}>
      <header className={styles.banner}>
        <span className={styles.bannerIcon}>
          <Headphones size={34} />
        </span>
        <div className={styles.bannerCopy}>
          <h1>{t("title")}</h1>
          <p>{t("description")}</p>
        </div>
        <div className={styles.bannerFeatures}>
          <span>
            <MessageCircle size={25} />
            {t("personal")}
          </span>
          <span>
            <Layers3 size={25} />
            {t("tailored")}
          </span>
          <span>
            <Zap size={25} />
            {t("official")}
          </span>
        </div>
      </header>
      <nav className={styles.breadcrumb} aria-label={t("breadcrumb")}>
        <Link href="/">{t("home")}</Link>
        <Chevron size={13} />
        <span>{t("title")}</span>
      </nav>
      <div className={styles.layout}>
        <section className={styles.panel}>
          <h2>{t("request")}</h2>
          <p>{t("requestDescription")}</p>
          <form onSubmit={prepare} onChange={() => setPrepared(false)} className={styles.form}>
            <div className={styles.fields}>
              <label className={styles.field}>
                <span>
                  {t("area")} <b>*</b>
                </span>
                <input required type="number" min="1" max="100000" placeholder="120" />
              </label>
              <fieldset className={styles.radioField}>
                <legend>
                  {t("finishing")} <b>*</b>
                </legend>
                <div>
                  <label>
                    <input type="radio" name="finishing" value="yes" required defaultChecked />
                    {t("yesFinishing")}
                  </label>
                  <label>
                    <input type="radio" name="finishing" value="no" />
                    {t("noFinishing")}
                  </label>
                </div>
              </fieldset>
              <label className={`${styles.field} ${styles.wide}`}>
                <span>{t("budget")}</span>
                <select defaultValue="">
                  <option value="">{t("chooseBudget")}</option>
                  {["under100", "100to250", "250to500", "over500"].map((key) => (
                    <option key={key} value={key}>
                      {t(`budgets.${key}`)}
                    </option>
                  ))}
                </select>
              </label>
              <label className={styles.field}>
                <span>
                  {t("name")} <b>*</b>
                </span>
                <input required autoComplete="name" />
              </label>
              <label className={styles.field}>
                <span>
                  {t("phone")} <b>*</b>
                </span>
                <input required type="tel" autoComplete="tel" placeholder="+20" />
              </label>
              <label className={styles.field}>
                <span>
                  {t("email")} <b>*</b>
                </span>
                <input required type="email" autoComplete="email" />
              </label>
              <label className={styles.field}>
                <span>{t("company")}</span>
                <select defaultValue="">
                  <option value="">{t("anyCompany")}</option>
                  {companyDirectory.map((company) => (
                    <option value={company.slug} key={company.slug}>
                      {company.name}
                    </option>
                  ))}
                </select>
              </label>
              <label className={`${styles.field} ${styles.wide}`}>
                <span>
                  {t("needs")} <b>*</b>
                </span>
                <textarea
                  required
                  maxLength={500}
                  rows={4}
                  value={details}
                  onChange={(event) => setDetails(event.target.value)}
                  placeholder={t("needsPlaceholder")}
                />
                <small className={styles.counter}>{details.length} / 500</small>
              </label>
            </div>
            <label className={styles.consent}>
              <input type="checkbox" required />
              <span>
                {t("consent")} <Link href="/help/policies#privacy">{t("privacy")}</Link>.
              </span>
            </label>
            <button type="submit" className={styles.submit}>
              <Headphones size={19} />
              {t("prepare")}
            </button>
            <p className={styles.disclaimer}>{t("disclaimer")}</p>
            {prepared && (
              <p className={styles.success} role="status">
                <CheckCircle2 size={19} />
                {t("prepared")}
              </p>
            )}
          </form>
        </section>
        <aside className={styles.aside}>
          <div className={styles.art}>
            <Image
              src="/images/home/assistance-interior.webp"
              alt={t("artAlt")}
              width={550}
              height={348}
            />
          </div>
          <section className={styles.panel}>
            <h2>{t("why")}</h2>
            <div className={styles.benefits}>
              {(
                [
                  { icon: Headphones, key: "guidance" },
                  { icon: Layers3, key: "solution" },
                  { icon: ShieldCheck, key: "companies" },
                ] as const
              ).map(({ icon: Icon, key }) => (
                <div key={key}>
                  <span>
                    <Icon size={24} />
                  </span>
                  <div>
                    <strong>{t(`benefits.${key}.title`)}</strong>
                    <p>{t(`benefits.${key}.description`)}</p>
                  </div>
                </div>
              ))}
            </div>
          </section>
        </aside>
      </div>
    </main>
  );
}
