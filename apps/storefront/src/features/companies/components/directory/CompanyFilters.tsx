"use client";

import { Layers3, MapPin, Tag } from "lucide-react";
import styles from "../../directory-reference.module.css";

import { type CompanyDirectoryModel } from "./useCompanyDirectory";
import { services } from "./useCompanyDirectory";
export function CompanyFilters({ model }: { model: CompanyDirectoryModel }) {
  const {
    referencePreview,
    t,
    locale,
    query,
    setQuery,
    region,
    setRegion,
    brand,
    setBrand,
    service,
    setService,
    setPage,
    brands,
  } = model;
  return (
    <>
      <section className={styles.filters} aria-label={t("filters.title")}>
        {!referencePreview && (
          <input
            className={styles.query}
            type="search"
            aria-label={t("title")}
            placeholder={
              locale === "ar" ? "شركة أو مدينة أو علامة تجارية" : "Company, city or brand"
            }
            value={query}
            onChange={(event) => {
              setQuery(event.target.value);
              setPage(1);
            }}
          />
        )}
        <strong>{t("reference.filterTitle")}</strong>
        <label className={styles.filter}>
          <MapPin size={19} />
          <span>{t("filters.region")}:</span>
          <select
            disabled={referencePreview}
            value={region}
            onChange={(e) => {
              setRegion(e.target.value);
              setPage(1);
            }}
          >
            <option value="all">{t("filters.allRegions")}</option>
            {(["Cairo", "Giza", "Alexandria"] as const).map((value) => (
              <option key={value} value={value}>
                {t(`regions.${value}`)}
              </option>
            ))}
          </select>
        </label>
        <label className={styles.filter}>
          <Tag size={19} />
          <span>{t("filters.brand")}:</span>
          <select
            disabled={referencePreview}
            value={brand}
            onChange={(e) => {
              setBrand(e.target.value);
              setPage(1);
            }}
          >
            <option value="all">{referencePreview ? "All Brands" : t("filters.allBrands")}</option>
            {brands.map((value) => (
              <option key={value} value={value}>
                {value}
              </option>
            ))}
          </select>
        </label>
        <label className={styles.filter}>
          <Layers3 size={19} />
          <span>{t("filters.service")}:</span>
          <select
            disabled={referencePreview}
            value={service}
            onChange={(e) => {
              setService(e.target.value);
              setPage(1);
            }}
          >
            <option value="all">
              {referencePreview ? "All Services" : t("filters.allServices")}
            </option>
            {services.map((value) => (
              <option key={value} value={value}>
                {t(`services.${value}`)}
              </option>
            ))}
          </select>
        </label>
      </section>
    </>
  );
}
