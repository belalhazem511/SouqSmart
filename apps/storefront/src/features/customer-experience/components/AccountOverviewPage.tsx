"use client";

import { ArrowUpRight, ClipboardList, Heart, Package, ShieldCheck, ShoppingCart } from "lucide-react";
import { useLocale, useTranslations } from "next-intl";
import { Link } from "@/i18n/navigation";
import serviceStyles from "@/features/customer-services/customer-services.module.css";
import { sampleOrders, sampleQuotations } from "../data/customer-experience.data";
import { useCustomerExperience } from "../state/CustomerExperienceProvider";
import { formatPrice } from "../utils/format-price";
import { CustomerPageHeader } from "./CustomerPageHeader";
import { CustomerSectionNav } from "./CustomerSectionNav";
import styles from "../customer-experience.module.css";

export function AccountOverviewPage() {
  const t = useTranslations("Account");
  const orderT = useTranslations("Orders");
  const locale = useLocale();
  const { wishlistSlugs, cartCount } = useCustomerExperience();
  const latestOrder = sampleOrders[0];

  return (
    <main className={styles.customerPage}>
      <CustomerPageHeader eyebrow={t("eyebrow")} title={t("title")} description={t("description")} />
      <CustomerSectionNav />
      <section className={styles.accountWelcome}>
        <div className={styles.accountAvatarLarge}>G</div>
        <div><span className={styles.pageEyebrow}>{t("guestLabel")}</span><h2>{t("welcomeTitle")}</h2><p>{t("welcomeDescription")}</p></div>
        <div className={serviceStyles.buttonRow}>
          <Link href="/auth/login" className={serviceStyles.secondaryButton}>{t("signIn")}</Link>
          <Link href="/auth/register" className={serviceStyles.primaryButton}>{t("createAccount")}</Link>
        </div>
        <span className={styles.previewBadge}>{t("previewMode")}</span>
      </section>

      <div className={styles.statGrid}>
        <Link href="/orders" className={styles.statCard}><span className={styles.statIcon}><Package size={19} /></span><small>{t("stats.orders")}</small><strong>{sampleOrders.length}</strong><span>{t("stats.view")}</span></Link>
        <Link href="/account/quotations" className={styles.statCard}><span className={styles.statIcon}><ClipboardList size={19} /></span><small>{t("stats.quotations")}</small><strong>{sampleQuotations.length}</strong><span>{t("stats.view")}</span></Link>
        <Link href="/account/wishlist" className={styles.statCard}><span className={styles.statIcon}><Heart size={19} /></span><small>{t("stats.saved")}</small><strong>{wishlistSlugs.length}</strong><span>{t("stats.view")}</span></Link>
        <Link href="/cart" className={styles.statCard}><span className={styles.statIcon}><ShoppingCart size={19} /></span><small>{t("stats.cart")}</small><strong>{cartCount}</strong><span>{t("stats.view")}</span></Link>
      </div>

      <div className={styles.accountDashboardGrid}>
        <section className={styles.contentPanel}>
          <div className={styles.panelTitleRow}><div><span className={styles.pageEyebrow}>{t("recentActivity")}</span><h2>{t("latestOrder")}</h2></div><Link href="/orders" className={styles.inlineLink}>{t("viewAll")} <ArrowUpRight size={15} /></Link></div>
          <div className={styles.orderPreviewRow}>
            <div className={styles.orderPreviewIdentity}><span className={styles.orderPreviewIcon}><Package size={18} /></span><div><strong>{latestOrder.id}</strong><small>{t("placedOn", { date: new Date(`${latestOrder.placedAt}T00:00:00`).toLocaleDateString(locale === "ar" ? "ar-EG" : "en-EG") })}</small></div></div>
            <span className={`${styles.statusPill} ${styles.statusInTransit}`}>{orderT(`statuses.${latestOrder.status}`)}</span>
            <strong>{formatPrice(latestOrder.total, locale)}</strong>
            <Link href={`/orders/${latestOrder.id}`} className={styles.iconLink} aria-label={t("openOrder")}><ArrowUpRight size={17} /></Link>
          </div>
        </section>

        <section className={styles.accountSecurityCard}>
          <span className={styles.securityIcon}><ShieldCheck size={22} /></span>
          <h2>{t("securityCard.title")}</h2>
          <p>{t("securityCard.description")}</p>
          <Link href="/account/security" className={styles.secondaryButtonLink}>{t("securityCard.action")} <ArrowUpRight size={15} /></Link>
        </section>
      </div>
    </main>
  );
}
