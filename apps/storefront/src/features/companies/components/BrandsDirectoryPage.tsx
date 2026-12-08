import Image from "@/components/media/DemoImage";
import { getDemoLogo } from "@/components/media/demo-media";
import { ArrowRight, BadgeCheck, Boxes, Grid2X2, Headphones, ShieldCheck, Truck } from "lucide-react";
import { useLocale, useTranslations } from "next-intl";
import { Link } from "@/i18n/navigation";
import type { BrandDirectoryItem } from "../data/companies.data";
import styles from "../companies.module.css";

type BrandsDirectoryPageProps = { brands: BrandDirectoryItem[] };

export function BrandsDirectoryPage({ brands }: BrandsDirectoryPageProps) {
  const t = useTranslations("Brands");
  const locale = useLocale();
  const number = (value: number) => new Intl.NumberFormat(locale === "ar" ? "ar-EG" : "en-EG").format(value);

  return (
    <main className={styles.page}>
      <header className={styles.brandsHero}>
        <div><span className={styles.eyebrow}>{t("eyebrow")}</span><h1>{t("title")}</h1><p>{t("description")}</p></div>
        <div className={styles.brandsHeroVisual} aria-hidden="true"><div className={styles.brandHouse}><ShieldCheck size={72} strokeWidth={1.1} /></div><span><Grid2X2 size={20} /></span><span><Boxes size={20} /></span><span><BadgeCheck size={20} /></span></div>
      </header>
      <nav className={styles.breadcrumbs} aria-label={t("breadcrumbLabel")}><Link href="/">{t("home")}</Link><span aria-hidden="true">/</span><span aria-current="page">{t("title")}</span></nav>
      <div className={styles.brandsHeading}><div><h2>{t("allBrands")}</h2><p>{t("availableCount", { count: number(brands.length) })}</p></div><span className={styles.previewBadge}>{t("previewData")}</span></div>
      <div className={styles.brandGrid}>
        {brands.map((brand) => (
          <article className={styles.brandCard} key={brand.slug}>
            <div className={styles.brandLogo} data-tone={brand.tone}>{getDemoLogo(brand.name) ? <Image src={getDemoLogo(brand.name)!} alt={brand.name} width={240} height={88} /> : <span>{brand.name}</span>}</div>
            <div className={styles.brandMetrics}><span><Boxes size={15} /><strong>{number(brand.productCount)}</strong>{t("products")}</span><i /><span><Grid2X2 size={15} /><strong>{number(brand.categoryCount)}</strong>{t("categories")}</span></div>
            <p>{t(`items.${brand.slug}.description`)}</p>
            <div className={styles.brandProductVisual}><Image src={brand.featuredProduct.image} alt={t(`items.${brand.slug}.imageAlt`)} width={420} height={250} /></div>
            <div className={styles.brandCompanies}><span>{t("availableFrom")}</span><strong>{brand.companies.join(" · ")}</strong></div>
            <Link href={`/products?brand=${encodeURIComponent(brand.name)}`} className={styles.brandAction}>{t("viewProducts")}<ArrowRight size={16} /></Link>
          </article>
        ))}
      </div>
      <section className={styles.trustStrip}>
        <div><BadgeCheck size={25} /><span><strong>{t("trust.verified")}</strong><small>{t("trust.verifiedText")}</small></span></div>
        <div><ShieldCheck size={25} /><span><strong>{t("trust.original")}</strong><small>{t("trust.originalText")}</small></span></div>
        <div><Truck size={25} /><span><strong>{t("trust.delivery")}</strong><small>{t("trust.deliveryText")}</small></span></div>
        <div><Headphones size={25} /><span><strong>{t("trust.support")}</strong><small>{t("trust.supportText")}</small></span></div>
      </section>
      <p className={styles.previewNote}>{t("previewNote")}</p>
    </main>
  );
}
