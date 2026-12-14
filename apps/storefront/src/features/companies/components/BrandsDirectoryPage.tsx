"use client";
import { useState } from "react";
import Image from "@/components/media/DemoImage";
import { getDemoLogo } from "@/components/media/demo-media";
import {
  ArrowRight,
  BadgeCheck,
  Boxes,
  Grid2X2,
  Headphones,
  ShieldCheck,
  ShoppingCart,
  Truck,
} from "lucide-react";
import { useLocale, useTranslations } from "next-intl";
import { Link } from "@/i18n/navigation";
import type { BrandDirectoryItem } from "../data/companies.data";
import styles from "./brands-reference.module.css";

const referenceBrands = new Set(["avatto", "aqara", "sonoff", "shelly"]);
const referenceOrder = ["avatto", "aqara", "sonoff", "shelly"];

export function BrandsDirectoryPage({ brands }: { brands: BrandDirectoryItem[] }) {
  const t = useTranslations("Brands");
  const locale = useLocale();
  const [sort, setSort] = useState("featured");
  const number = (value: number) =>
    new Intl.NumberFormat(locale === "ar" ? "ar-EG" : "en-EG").format(value);
  const sorted = [...brands].sort((a, b) =>
    sort === "name"
      ? a.name.localeCompare(b.name, locale)
      : sort === "products"
        ? b.productCount - a.productCount
        : (referenceOrder.includes(a.slug)
            ? referenceOrder.indexOf(a.slug)
            : referenceOrder.length) -
          (referenceOrder.includes(b.slug)
            ? referenceOrder.indexOf(b.slug)
            : referenceOrder.length),
  );
  return (
    <main className={styles.page}>
      <header className={styles.hero}>
        <div>
          <h1>{t("title")}</h1>
          <p>{t("description")}</p>
        </div>
      </header>
      <nav className={styles.breadcrumbs} aria-label={t("breadcrumbLabel")}>
        <Link href="/">{t("home")}</Link>
        <span aria-hidden="true">›</span>
        <span aria-current="page">{t("title")}</span>
      </nav>
      <div className={styles.heading}>
        <div>
          <h2>{t("allBrands")}</h2>
          <p>{t("reference.subtitle")}</p>
        </div>
        <label className={styles.sort}>
          <span>{t("reference.sort")}</span>
          <select value={sort} onChange={(e) => setSort(e.target.value)}>
            <option value="featured">{t("reference.featured")}</option>
            <option value="products">{t("reference.productCount")}</option>
            <option value="name">{t("reference.name")}</option>
          </select>
        </label>
      </div>
      <div className={styles.grid}>
        {sorted.map((brand) => (
          <article key={brand.slug} className={styles.card}>
            <div className={styles.logo}>
              {referenceBrands.has(brand.slug) ? (
                <Image
                  src={`/images/home/reference/${brand.slug}.webp`}
                  alt={brand.name}
                  width={220}
                  height={65}
                />
              ) : getDemoLogo(brand.name) ? (
                <Image src={getDemoLogo(brand.name)!} alt={brand.name} width={220} height={65} />
              ) : (
                <strong>{brand.name}</strong>
              )}
            </div>
            <div className={styles.metrics}>
              <span>
                <Boxes size={17} />
                <strong>{number(brand.productCount)}</strong>
                {t("products")}
              </span>
              <span>
                <Grid2X2 size={16} />
                <strong>{number(brand.categoryCount)}</strong>
                {t("categories")}
              </span>
            </div>
            <p>{t(`items.${brand.slug}.description`)}</p>
            <div className={styles.art}>
              <Image
                src={
                  referenceBrands.has(brand.slug)
                    ? `/images/companies/brand-${brand.slug}.webp`
                    : brand.featuredProduct.image
                }
                alt={t(`items.${brand.slug}.imageAlt`)}
                width={280}
                height={125}
              />
            </div>
            <Link
              href={`/products?brand=${encodeURIComponent(brand.name)}`}
              className={styles.action}
            >
              <ShoppingCart size={17} />
              {t("viewProducts")}
              <ArrowRight size={15} />
            </Link>
          </article>
        ))}
      </div>
      <section className={styles.trust}>
        {[BadgeCheck, ShieldCheck, Truck, Headphones].map((Icon, i) => {
          const key = ["verified", "original", "delivery", "support"][i];
          return (
            <div key={key}>
              <Icon size={32} />
              <span>
                <strong>{t(`trust.${key}`)}</strong>
                <small>{t(`trust.${key}Text`)}</small>
              </span>
            </div>
          );
        })}
      </section>
      <p className={styles.note}>{t("previewNote")}</p>
    </main>
  );
}
