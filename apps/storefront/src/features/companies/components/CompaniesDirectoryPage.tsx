"use client";

import Image from "@/components/media/DemoImage";
import { getDemoLogo } from "@/components/media/demo-media";
import { useMemo, useState } from "react";
import { ArrowRight, Building2, MapPin, Package, Search, ShieldCheck, SlidersHorizontal, Star, Tag, Wrench } from "lucide-react";
import { useLocale, useTranslations } from "next-intl";
import { Link } from "@/i18n/navigation";
import { companyDirectory, type CompanyService } from "../data/companies.data";
import styles from "../companies.module.css";

type SortMode = "relevant" | "products" | "rating";

export function CompaniesDirectoryPage() {
  const t = useTranslations("Companies");
  const locale = useLocale();
  const [query, setQuery] = useState("");
  const [region, setRegion] = useState("all");
  const [brand, setBrand] = useState("all");
  const [service, setService] = useState("all");
  const [sort, setSort] = useState<SortMode>("relevant");

  const brands = useMemo(() => [...new Set(companyDirectory.flatMap((company) => company.brandNames))].sort(), []);
  const filteredCompanies = useMemo(() => {
    const normalizedQuery = query.trim().toLocaleLowerCase();
    const filtered = companyDirectory.filter((company) => {
      const matchesQuery = !normalizedQuery || [company.name, company.city, ...company.brandNames]
        .join(" ").toLocaleLowerCase().includes(normalizedQuery);
      const matchesRegion = region === "all" || company.region === region;
      const matchesBrand = brand === "all" || company.brandNames.includes(brand);
      const matchesService = service === "all" || company.serviceKeys.includes(service as CompanyService);
      return matchesQuery && matchesRegion && matchesBrand && matchesService;
    });

    if (sort === "products") return filtered.sort((a, b) => b.productCount - a.productCount);
    if (sort === "rating") return filtered.sort((a, b) => b.rating - a.rating);
    return filtered;
  }, [brand, query, region, service, sort]);

  const number = (value: number) => new Intl.NumberFormat(locale === "ar" ? "ar-EG" : "en-EG").format(value);

  return (
    <main className={styles.page}>
      <nav className={styles.breadcrumbs} aria-label={t("breadcrumbLabel")}>
        <Link href="/">{t("home")}</Link><span aria-hidden="true">/</span><span aria-current="page">{t("title")}</span>
      </nav>

      <header className={styles.directoryHero}>
        <div className={styles.heroCopy}>
          <span className={styles.eyebrow}>{t("eyebrow")}</span>
          <h1>{t("title")}</h1>
          <p>{t("description")}</p>
          <div className={styles.heroMeta}><ShieldCheck size={17} /><span>{t("verifiedDirectory")}</span></div>
        </div>
        <div className={styles.heroVisual} aria-hidden="true">
          <div className={styles.heroGlow} />
          <Building2 className={styles.heroBuilding} strokeWidth={1.1} />
          <span className={`${styles.heroDevice} ${styles.heroDeviceOne}`}><Wrench size={19} /></span>
          <span className={`${styles.heroDevice} ${styles.heroDeviceTwo}`}><ShieldCheck size={19} /></span>
          <span className={`${styles.heroDevice} ${styles.heroDeviceThree}`}><Tag size={19} /></span>
        </div>
      </header>

      <section className={styles.filterPanel} aria-label={t("filters.title")}>
        <div className={styles.filterHeading}><SlidersHorizontal size={17} /><strong>{t("filters.title")}</strong></div>
        <label className={styles.searchField}>
          <Search size={17} />
          <span className={styles.srOnly}>{t("filters.searchLabel")}</span>
          <input value={query} onChange={(event) => setQuery(event.target.value)} placeholder={t("filters.searchPlaceholder")} />
        </label>
        <label className={styles.selectField}>
          <span>{t("filters.region")}</span>
          <select value={region} onChange={(event) => setRegion(event.target.value)}>
            <option value="all">{t("filters.allRegions")}</option>
            <option value="Cairo">{t("regions.Cairo")}</option>
            <option value="Giza">{t("regions.Giza")}</option>
            <option value="Alexandria">{t("regions.Alexandria")}</option>
          </select>
        </label>
        <label className={styles.selectField}>
          <span>{t("filters.brand")}</span>
          <select value={brand} onChange={(event) => setBrand(event.target.value)}>
            <option value="all">{t("filters.allBrands")}</option>
            {brands.map((item) => <option value={item} key={item}>{item}</option>)}
          </select>
        </label>
        <label className={styles.selectField}>
          <span>{t("filters.service")}</span>
          <select value={service} onChange={(event) => setService(event.target.value)}>
            <option value="all">{t("filters.allServices")}</option>
            {(["installation", "integration", "support", "warranty", "configuration", "siteSurvey"] as CompanyService[]).map((item) => <option value={item} key={item}>{t(`services.${item}`)}</option>)}
          </select>
        </label>
      </section>

      <div className={styles.resultsBar}>
        <div><h2>{t("results.title")}</h2><p>{t("results.count", { count: number(filteredCompanies.length) })}</p></div>
        <label className={styles.sortField}><span>{t("results.sort")}</span>
          <select value={sort} onChange={(event) => setSort(event.target.value as SortMode)}>
            <option value="relevant">{t("sort.relevant")}</option>
            <option value="products">{t("sort.products")}</option>
            <option value="rating">{t("sort.rating")}</option>
          </select>
        </label>
      </div>

      {filteredCompanies.length ? (
        <div className={styles.companyGrid}>
          {filteredCompanies.map((company) => (
            <article className={styles.companyCard} key={company.slug}>
              <div className={styles.companyCardTop}>
                <span className={styles.companyMark} data-tone={company.tone}>{getDemoLogo(company.name) ? <Image src={getDemoLogo(company.name)!} alt={company.name} width={96} height={96} /> : company.initial}</span>
                <div className={styles.companyIdentity}><h3>{company.name}<Building2 size={15} /></h3><span><MapPin size={13} />{t(`cities.${company.city}`)}</span></div>
                <span className={styles.rating}><Star size={14} fill="currentColor" />{company.rating.toFixed(1)}</span>
              </div>
              <Link href={`/companies/${company.slug}`} className={styles.companyImageLink} aria-label={t("viewCompany", { company: company.name })}>
                {company.featuredProduct ? <Image src={company.featuredProduct.image} alt="" width={520} height={220} /> : <Building2 size={48} />}
              </Link>
              <p className={styles.companyDescription}>{t(`items.${company.descriptionKey}.description`)}</p>
              <div className={styles.serviceTags}>
                {company.serviceKeys.slice(0, 3).map((item) => <span key={item}>{t(`services.${item}`)}</span>)}
              </div>
              <div className={styles.companyStats}>
                <span><Package size={15} /><strong>{number(company.productCount)}</strong>{t("stats.products")}</span>
                <span><Tag size={15} /><strong>{number(company.brandNames.length)}</strong>{t("stats.brands")}</span>
                <span><Star size={14} /><strong>{company.rating.toFixed(1)}</strong>{t("stats.rating")}</span>
              </div>
              <div className={styles.cardActions}>
                <Link href={`/companies/${company.slug}#products`} className={styles.primaryAction}>{t("actions.viewProducts")}<ArrowRight size={15} /></Link>
                <Link href={`/companies/${company.slug}`} className={styles.secondaryAction}>{t("actions.profile")}</Link>
              </div>
            </article>
          ))}
        </div>
      ) : (
        <div className={styles.emptyState}><Building2 size={28} /><h3>{t("empty.title")}</h3><p>{t("empty.description")}</p><button type="button" onClick={() => { setQuery(""); setRegion("all"); setBrand("all"); setService("all"); setSort("relevant"); }}>{t("empty.reset")}</button></div>
      )}
      <p className={styles.previewNote}>{t("previewNote")}</p>
    </main>
  );
}
