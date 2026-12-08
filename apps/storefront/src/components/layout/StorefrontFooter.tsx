import { CheckCircle2, ShieldCheck } from "lucide-react";
import { useTranslations } from "next-intl";
import { Link } from "@/i18n/navigation";
import { BrandLogo } from "./BrandLogo";
import styles from "./storefront-shell.module.css";

export function StorefrontFooter() {
  const t = useTranslations("Footer");

  const trustItems = [t("trustOne"), t("trustTwo"), t("trustThree")];

  return (
    <footer className={styles.footer}>
      <div className={styles.footerMain}>
        <div className={styles.footerBrand}>
          <BrandLogo compact />
          <span className={styles.footerDivider} />
          <div>
            <strong>{t("tagline")}</strong>
            <p>{t("description")}</p>
          </div>
        </div>

        <ul className={styles.footerTrustList}>
          {trustItems.map((item) => (
            <li key={item}>
              <CheckCircle2 size={15} />
              <span>{item}</span>
            </li>
          ))}
        </ul>

        <ShieldCheck className={styles.footerWatermark} size={94} strokeWidth={1.1} />
      </div>

      <div className={styles.footerBottom}>
        <span>© 2026 SouqSmart. {t("copyright")}</span>
        <nav aria-label="Footer">
          <span>{t("about")}</span>
          <Link href="/help">{t("help")}</Link>
          <Link href="/help/policies#privacy">{t("privacy")}</Link>
          <Link href="/help/policies#terms">{t("terms")}</Link>
        </nav>
        <strong>{t("country")}</strong>
      </div>
    </footer>
  );
}
