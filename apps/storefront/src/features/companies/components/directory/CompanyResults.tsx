"use client";

import Image from "@/components/media/DemoImage";

import { ArrowRight, Check, Building2, FileText, MapPin, Package, Tag, Users } from "lucide-react";
import { Link } from "@/i18n/navigation";
import styles from "../../directory-reference.module.css";

import { type CompanyDirectoryModel } from "./useCompanyDirectory";
export function CompanyResults({ model }: { model: CompanyDirectoryModel }) {
  const {
    referencePreview,
    t,
    setRegion,
    setBrand,
    setService,
    setSort,
    setPage,

    visible,
    number,
  } = model;
  return (
    <>
      {visible.length ? (
        <div className={styles.grid}>
          {visible.map((company) => (
            <article className={styles.card} key={company.slug}>
              <div className={styles.cardTop}>
                <div className={styles.identity}>
                  {referencePreview ? (
                    <div className={styles.name}>
                      {company.logo && (
                        <Image
                          src={company.logo}
                          alt={company.name}
                          width={company.logoWidth}
                          height={company.logoHeight}
                        />
                      )}
                      {company.verified && (
                        <span
                          className={styles.verified}
                          role="img"
                          aria-label={t("reference.verified")}
                        >
                          <Check size={12} strokeWidth={2.4} />
                        </span>
                      )}
                    </div>
                  ) : (
                    <Link className={styles.name} href={`/companies/${company.slug}`}>
                      {company.logo ? (
                        <Image
                          src={company.logo}
                          alt={company.name}
                          width={company.logoWidth}
                          height={company.logoHeight}
                        />
                      ) : (
                        <>
                          <strong>{company.name}</strong>
                        </>
                      )}
                      {company.verified && (
                        <span
                          className={styles.verified}
                          role="img"
                          aria-label={t("reference.verified")}
                        >
                          <Check size={12} strokeWidth={2.4} />
                        </span>
                      )}
                    </Link>
                  )}
                  <span className={styles.location}>
                    <MapPin size={16} />
                    {company.city}, {t("reference.egypt")}
                  </span>
                </div>
                {referencePreview ? (
                  <div className={styles.art}>
                    {company.art && <Image src={company.art} alt="" width={220} height={124} />}
                  </div>
                ) : (
                  <Link
                    className={styles.art}
                    href={`/companies/${company.slug}`}
                    aria-label={t("viewCompany", { company: company.name })}
                  >
                    {company.art ? (
                      <Image src={company.art} alt="" width={220} height={124} />
                    ) : (
                      <Building2 size={40} />
                    )}
                  </Link>
                )}
              </div>
              <p className={styles.description}>{company.description}</p>
              <div className={styles.tags}>
                {company.services.map(({ label, Icon }) => (
                  <span key={label}>
                    <Icon size={15} />
                    {label}
                  </span>
                ))}
              </div>
              <div className={styles.stats}>
                <span>
                  <Package size={16} />
                  <strong>{number(company.productCount)}</strong> {t("stats.products")}
                </span>
                <span>
                  <Tag size={16} />
                  <strong>{number(company.brandCount)}</strong> {t("stats.brands")}
                </span>
                {company.customers !== "—" && (
                  <span>
                    <Users size={16} />
                    <strong>{company.customers}</strong> {t("reference.customers")}
                  </span>
                )}
              </div>
              <div className={styles.actions}>
                {referencePreview ? (
                  <>
                    <button type="button" disabled className={styles.primary}>
                      <Package size={17} />
                      {t("reference.viewProducts")}
                      <ArrowRight size={15} />
                    </button>
                    <button type="button" disabled className={styles.secondary}>
                      <FileText size={17} />
                      {t("reference.quotation")}
                    </button>
                  </>
                ) : (
                  <>
                    <Link className={styles.primary} href={`/companies/${company.slug}#products`}>
                      <Package size={17} />
                      {t("reference.viewProducts")}
                      <ArrowRight size={15} />
                    </Link>
                    <Link
                      className={styles.secondary}
                      href={`/quotations/new?company=${encodeURIComponent(company.slug)}`}
                    >
                      <FileText size={17} />
                      {t("reference.quotation")}
                    </Link>
                  </>
                )}
              </div>
            </article>
          ))}
        </div>
      ) : (
        <section className={styles.empty}>
          <Building2 size={30} />
          <h2>{t("empty.title")}</h2>
          <p>{t("empty.description")}</p>
          <button
            type="button"
            onClick={() => {
              setRegion("all");
              setBrand("all");
              setService("all");
              setSort("relevant");
              setPage(1);
            }}
          >
            {t("empty.reset")}
          </button>
        </section>
      )}
    </>
  );
}
