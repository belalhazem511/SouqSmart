import Image from "next/image";
import { ArrowRight, FileText, LayoutGrid } from "lucide-react";
import { useTranslations } from "next-intl";
import { Link } from "@/i18n/navigation";
import styles from "../home.module.css";

export function HeroBanner() {
  const t = useTranslations("Home.hero");

  return (
    <section className={styles.hero} aria-labelledby="home-hero-title">
      <div className={styles.heroContent}>
        <span className={styles.heroEyebrow}>{t("eyebrow")}</span>
        <h1 id="home-hero-title">{t("title")}</h1>
        <p>{t("description")}</p>
        <div className={styles.heroActions}>
          <Link href="#quotation-assistance" className={styles.heroPrimaryAction}>
            <FileText size={17} />
            <span>{t("createQuotation")}</span>
            <ArrowRight size={16} className={styles.heroArrow} aria-hidden="true" />
          </Link>
          <Link href="/products" className={styles.heroSecondaryAction}>
            <LayoutGrid size={17} />
            <span>{t("browseProducts")}</span>
            <ArrowRight size={16} className={styles.heroArrow} aria-hidden="true" />
          </Link>
        </div>
      </div>

      <div className={styles.heroVisual}>
        <Image
          src="/images/smart-home-hero.png"
          alt={t("imageAlt")}
          width={649}
          height={246}
          sizes="(max-width: 640px) 100vw, (max-width: 900px) 59vw, 50vw"
          priority
        />
      </div>
      <div className={styles.heroGlow} aria-hidden="true" />
    </section>
  );
}
