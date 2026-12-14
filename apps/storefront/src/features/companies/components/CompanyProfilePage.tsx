import Image from "@/components/media/DemoImage";
import { getDemoLogo } from "@/components/media/demo-media";
import {
  ArrowRight,
  Building2,
  CheckCircle2,
  Headphones,
  MapPin,
  Package,
  ShieldCheck,
  Star,
  Wrench,
} from "lucide-react";
import { useLocale, useTranslations } from "next-intl";
import { Link } from "@/i18n/navigation";
import { getCompanyProducts, type CompanyDirectoryItem } from "../data/companies.data";
import { CatalogProductGrid } from "@/features/products/components/CatalogProductGrid";
import styles from "../companies.module.css";

type CompanyProfilePageProps = { company: CompanyDirectoryItem };

export function CompanyProfilePage({ company }: CompanyProfilePageProps) {
  const t = useTranslations("Companies");
  const locale = useLocale();
  const number = (value: number) =>
    new Intl.NumberFormat(locale === "ar" ? "ar-EG" : "en-EG").format(value);
  const products = getCompanyProducts(company.name).sort((a, b) => b.rating - a.rating);

  return (
    <main className={`${styles.page} ${styles.profilePage}`}>
      <nav className={styles.breadcrumbs} aria-label={t("breadcrumbLabel")}>
        <Link href="/">{t("home")}</Link>
        <span>/</span>
        <Link href="/companies">{t("title")}</Link>
        <span>/</span>
        <span aria-current="page">{company.name}</span>
      </nav>
      <header className={styles.profileHero}>
        <div className={styles.profileLogo} data-tone={company.tone}>
          {getDemoLogo(company.name) ? (
            <Image src={getDemoLogo(company.name)!} alt={company.name} width={144} height={144} />
          ) : (
            company.initial
          )}
        </div>
        <div className={styles.profileHeroCopy}>
          <h1>{company.name}</h1>
          <p>{t(`items.${company.descriptionKey}.description`)}</p>
          <div className={styles.profileMeta}>
            <span>
              <Building2 size={16} />
              {t("profile.company")}
            </span>
            <span>
              <MapPin size={16} />
              {t(`cities.${company.city}`)}
            </span>
            <span>
              <Star size={16} fill="currentColor" />
              {company.rating.toFixed(1)} {t("stats.rating")}
            </span>
          </div>
        </div>
        <div className={styles.profileHeroArt} aria-hidden="true" />
      </header>
      <nav className={styles.profileTabs} aria-label={t("profile.sections")}>
        <a className={styles.profileTabActive} href="#overview">
          {t("profile.overview")}
        </a>
        <a href="#products">{t("profile.products", { count: number(company.productCount) })}</a>
        <a href="#brands">{t("profile.brands", { count: number(company.brandNames.length) })}</a>
      </nav>
      <div className={styles.profileLayout}>
        <aside className={styles.profileAside} id="overview">
          <section className={styles.profilePanel}>
            <h2>{t("profile.about", { company: company.name })}</h2>
            <p>{t(`items.${company.aboutKey}.about`)}</p>
            <div className={styles.companyTrustPoints}>
              <span>
                <ShieldCheck size={24} />
                <strong>{t("profile.trustedPartner")}</strong>
              </span>
              <span>
                <Headphones size={24} />
                <strong>{t("profile.expertSupport")}</strong>
              </span>
              <span>
                <Wrench size={24} />
                <strong>{t("profile.installationSetup")}</strong>
              </span>
            </div>
          </section>
          <section className={styles.profilePanel}>
            <h2>{t("profile.serviceAreas")}</h2>
            <p>{t("profile.serviceAreasDescription")}</p>
            <div className={styles.areaList}>
              {company.serviceAreas.map((area) => (
                <span key={area}>
                  <MapPin size={14} />
                  {t(`cities.${area}`)}
                </span>
              ))}
            </div>
          </section>
          <section className={styles.profilePanel} id="brands">
            <h2>{t("profile.availableBrands")}</h2>
            <div className={styles.profileBrandList}>
              {company.brandNames.map((brand) => (
                <Link href={`/products?brand=${encodeURIComponent(brand)}`} key={brand}>
                  <span className={styles.profileBrandMark}>
                    {["AVATTO", "Aqara", "SONOFF", "Shelly"].includes(brand) ? (
                      <Image
                        src={`/images/home/reference/${brand.toLowerCase()}.webp`}
                        alt={brand}
                        width={112}
                        height={48}
                      />
                    ) : (
                      brand
                    )}
                  </span>
                  <span>{brand}</span>
                  <ArrowRight size={14} />
                </Link>
              ))}
            </div>
          </section>
        </aside>
        <div className={styles.profileMain}>
          <section className={styles.profileProducts} id="products">
            <div className={styles.profileSectionHeading}>
              <div>
                <h2>{t("profile.featuredProducts", { company: company.name })}</h2>
                <p>{t("profile.featuredDescription")}</p>
              </div>
              <Link href={`/products?q=${encodeURIComponent(company.name)}`}>
                {t("profile.browseCatalog")}
                <ArrowRight size={15} />
              </Link>
            </div>
            <CatalogProductGrid
              products={products.slice(0, 4)}
              className={styles.companyProductsGrid}
              preferredSeller={company.name}
              compact
              referenceCatalog
            />
          </section>
          <div className={styles.profileBottomGrid}>
            <section className={styles.profilePanel}>
              <h2>{t("profile.companyServices")}</h2>
              <div className={styles.profileServices}>
                {company.serviceKeys.map((service) => (
                  <span key={service}>
                    <CheckCircle2 size={15} />
                    {t(`services.${service}`)}
                  </span>
                ))}
              </div>
              <p className={styles.profileMuted}>{t("profile.servicesPreview")}</p>
            </section>
            <section className={styles.quotePanel}>
              <span className={styles.quoteIcon}>
                <Package size={25} />
              </span>
              <h2>{t("profile.requestQuote")}</h2>
              <p>{t("profile.quoteDescription", { company: company.name })}</p>
              <Link href="/quotations/new">
                {t("profile.getAssistance")}
                <ArrowRight size={16} />
              </Link>
            </section>
          </div>
        </div>
      </div>
      <p className={styles.previewNote}>{t("previewNote")}</p>
    </main>
  );
}
