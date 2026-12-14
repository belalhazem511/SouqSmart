"use client";

import Image from "@/components/media/DemoImage";

import { House } from "lucide-react";
import { Link } from "@/i18n/navigation";
import styles from "../directory-reference.module.css";

import { useCompanyDirectory } from "./directory/useCompanyDirectory";
import { CompanyFilters } from "./directory/CompanyFilters";
import { CompanyResults } from "./directory/CompanyResults";
import { type SortMode } from "./directory/useCompanyDirectory";
export function CompaniesDirectoryPage({
  referencePreview = false,
}: { referencePreview?: boolean } = {}) {
  const model = useCompanyDirectory({ referencePreview });
  const {
    t,
    sort,
    setSort,

    setPage,
    totalPages,
    currentPage,
    visibleTotal,
    visiblePages,
    number,
    Prev,
    Next,
  } = model;
  return (
    <main
      className={styles.page}
      data-reference-screen="companies-directory"
      data-visual-qa={referencePreview ? "snapshot" : undefined}
    >
      <section className={styles.intro}>
        <nav className={styles.breadcrumbs} aria-label={t("breadcrumbLabel")}>
          <Link href="/" aria-label={t("home")}>
            <House size={17} />
          </Link>
          <Next size={15} />
          <span aria-current="page">{t("title")}</span>
        </nav>
        <h1>{t("title")}</h1>
        <p>
          {referencePreview
            ? "Explore and connect with trusted smart-home solution providers in Egypt."
            : t("description")}
        </p>
        <Image
          className={styles.heroArt}
          src="/images/market/network.png"
          alt=""
          width={480}
          height={142}
        />
      </section>
      <CompanyFilters model={model} />
      <div className={styles.results}>
        <strong>{t("reference.results", { count: number(visibleTotal) })}</strong>
        <label className={styles.sort}>
          <span>{t("results.sort")}:</span>
          <select
            disabled={referencePreview}
            value={sort}
            onChange={(e) => {
              setSort(e.target.value as SortMode);
              setPage(1);
            }}
          >
            <option value="relevant">
              {referencePreview ? "Most Relevant" : t("sort.relevant")}
            </option>
            <option value="products">{t("sort.products")}</option>
            <option value="rating">{t("sort.rating")}</option>
          </select>
        </label>
      </div>
      <CompanyResults model={model} />
      <nav className={styles.pager} aria-label={t("reference.pagination")}>
        <button
          type="button"
          disabled={referencePreview || currentPage === 1}
          onClick={() => setPage(currentPage - 1)}
          aria-label={t("reference.previous")}
        >
          <Prev size={19} />
        </button>
        {Array.from({ length: visiblePages }, (_, i) => i + 1).map((value) => (
          <button
            type="button"
            key={value}
            disabled={referencePreview}
            aria-current={currentPage === value ? "page" : undefined}
            onClick={() => setPage(value)}
          >
            {number(value)}
          </button>
        ))}
        <button
          type="button"
          disabled={referencePreview || currentPage === totalPages}
          onClick={() => setPage(currentPage + 1)}
          aria-label={t("reference.next")}
        >
          <Next size={19} />
        </button>
      </nav>
      {!referencePreview && <p className={styles.preview}>{t("previewNote")}</p>}
    </main>
  );
}
