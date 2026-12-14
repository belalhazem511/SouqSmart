"use client";

import Image from "@/components/media/DemoImage";
import {
  ArrowRight,
  Bell,
  ClipboardList,
  FileText,
  Heart,
  House,
  LockKeyhole,
  MapPin,
  Package,
  Phone,
  Settings,
  ShieldCheck,
  UserRound,
} from "lucide-react";
import { useLocale, useTranslations } from "next-intl";
import { setDemoSession, useDemoSession } from "@/features/customer-services/state/demo-session";
import { Link, useRouter } from "@/i18n/navigation";
import { useCustomerServices } from "@/features/customer-services/state/CustomerServicesProvider";
import { productCatalog } from "@/features/products/data/products.data";
import { sampleOrders, sampleQuotations } from "../data/customer-experience.data";
import { useCustomerExperience } from "../state/CustomerExperienceProvider";
import { usePreviewAddresses } from "../state/preview-addresses";
import { formatPrice } from "../utils/format-price";
import styles from "./account-reference.module.css";

export function AccountOverviewPage() {
  const router = useRouter();
  const signedIn = useDemoSession();
  const t = useTranslations("Account");
  const orderT = useTranslations("Orders");
  const itemT = useTranslations("Catalog.items");
  const locale = useLocale();
  const { wishlistSlugs } = useCustomerExperience();
  const { profile } = useCustomerServices();
  const { addresses } = usePreviewAddresses();
  const metrics = [
    { icon: Package, label: t("stats.orders"), value: sampleOrders.length, href: "/orders" },
    {
      icon: ClipboardList,
      label: t("stats.quotations"),
      value: sampleQuotations.length,
      href: "/account/quotations",
    },
    {
      icon: Heart,
      label: t("stats.saved"),
      value: wishlistSlugs.length,
      href: "/account/wishlist",
    },
    {
      icon: MapPin,
      label: t("reference.savedAddresses"),
      value: addresses.length,
      href: "/account/addresses",
    },
  ];
  const tabs = [
    ...metrics.map(({ icon, label, href }) => ({ icon, label, href })),
    { icon: Bell, label: t("nav.notifications"), href: "/account/notifications" },
    { icon: ShieldCheck, label: t("nav.security"), href: "/account/security" },
  ];
  return (
    <main className={styles.page}>
      {signedIn && (
        <button
          className="ss-action"
          onClick={() => {
            setDemoSession(false);
            router.push("/auth/login");
          }}
        >
          {locale === "ar" ? "إنهاء الجلسة التجريبية" : "Sign out of demo"}
        </button>
      )}
      <nav className={styles.breadcrumb}>
        <Link href="/">
          <House size={16} />
        </Link>
        <span>›</span>
        <span>{t("title")}</span>
      </nav>
      <header className={styles.heading}>
        <div>
          <h1>{t("title")}</h1>
          <p>{t("description")}</p>
        </div>
      </header>
      <section className={styles.overviewHero}>
        <div className={styles.profile}>
          <span className={styles.avatar}>
            <UserRound size={55} />
          </span>
          <div>
            <h2>{profile.fullName || t("welcomeTitle")}</h2>
            {profile.email && <p>{profile.email}</p>}
            {profile.phone && (
              <p>
                <Phone size={15} />
                {profile.phone}
              </p>
            )}
            <p>
              <MapPin size={15} />
              {[profile.city, profile.governorate].filter(Boolean).join(", ")}
            </p>
          </div>
        </div>
        <div className={styles.metricsWrap}>
          <h3>{t("reference.overview")}</h3>
          <div className={styles.metrics}>
            {metrics.map(({ icon: Icon, label, value, href }) => (
              <Link href={href} key={href}>
                <Icon size={32} />
                <span>
                  <strong>{value}</strong>
                  <small>{label}</small>
                </span>
              </Link>
            ))}
          </div>
        </div>
      </section>
      <nav className={styles.tabs} aria-label={t("nav.label")}>
        {tabs.map(({ icon: Icon, label, href }, index) => (
          <Link key={href} href={href} data-active={index === 0}>
            <Icon size={22} />
            {label}
          </Link>
        ))}
      </nav>
      <div className={styles.dashboard}>
        <section className={styles.panel}>
          <header className={styles.panelHeader}>
            <div>
              <h2>{orderT("title")}</h2>
              <p>{t("reference.recentOrders")}</p>
            </div>
            <Link className={styles.inlineLink} href="/orders">
              {t("reference.allOrders")}
              <ArrowRight size={15} />
            </Link>
          </header>
          <div className={styles.orderList}>
            {sampleOrders.map((order) => {
              const item = order.vendorOrders[0]?.items[0],
                product = productCatalog.find((p) => p.slug === item?.productSlug);
              return (
                <article className={styles.orderCard} key={order.id}>
                  {product ? (
                    <span className={styles.productImage}>
                      <Image src={product.image} alt="" width={80} height={72} />
                    </span>
                  ) : (
                    <span className={styles.productImage}>
                      <Package size={30} />
                    </span>
                  )}
                  <div>
                    <strong>#{order.id}</strong>
                    <p>{product ? itemT(`${product.messageKey}.title`) : orderT("title")}</p>
                    <small>
                      {t("placedOn", {
                        date: new Date(order.placedAt + "T00:00:00").toLocaleDateString(
                          locale === "ar" ? "ar-EG" : "en-EG",
                        ),
                      })}
                    </small>
                  </div>
                  <strong>{formatPrice(order.total, locale)}</strong>
                  <span className={styles.status} data-status={order.status}>
                    {orderT(`statuses.${order.status}`)}
                  </span>
                  <Link className={styles.secondary} href={`/orders/${order.id}`}>
                    {t("stats.view")}
                  </Link>
                </article>
              );
            })}
          </div>
        </section>
        <div className={styles.dashboardSide}>
          <section className={styles.panel}>
            <header className={styles.panelHeader}>
              <div className={styles.panelIconHeading}>
                <UserRound size={26} />
                <div>
                  <h2>{t("reference.myProfile")}</h2>
                  <p>{t("reference.profileHint")}</p>
                </div>
              </div>
            </header>
            <div className={styles.profileLinks}>
              <Link href="/account/settings">
                <Settings size={23} />
                <span>
                  <strong>{t("reference.editProfile")}</strong>
                  <small>{t("reference.editProfileHint")}</small>
                </span>
                <ArrowRight size={17} />
              </Link>
              <Link href="/auth/forgot-password">
                <LockKeyhole size={23} />
                <span>
                  <strong>{t("reference.changePassword")}</strong>
                  <small>{t("security.passwordDescription")}</small>
                </span>
                <ArrowRight size={17} />
              </Link>
            </div>
            <div className={styles.authLinks}>
              <Link className={styles.secondary} href="/auth/login">
                {t("signIn")}
              </Link>
              <Link className={styles.primary} href="/auth/register">
                {t("createAccount")}
              </Link>
            </div>
            <p className={styles.note}>
              {t("guestLabel")} · {t("previewMode")}
            </p>
          </section>
          <section className={styles.panel}>
            <header className={styles.panelHeader}>
              <div className={styles.panelIconHeading}>
                <FileText size={25} />
                <div>
                  <h2>{t("reference.recentQuotations")}</h2>
                  <p>{t("reference.quotationHint")}</p>
                </div>
              </div>
              <Link className={styles.inlineLink} href="/account/quotations">
                {t("viewAll")}
                <ArrowRight size={15} />
              </Link>
            </header>
            <div className={styles.orderList}>
              {sampleQuotations.slice(0, 2).map((quotation) => (
                <Link
                  className={styles.quoteRow}
                  key={quotation.id}
                  href={`/account/quotations/${quotation.id}`}
                >
                  <FileText size={23} />
                  <div>
                    <strong>#{quotation.id}</strong>
                    <p>{quotation.property}</p>
                    <small>{quotation.createdAt}</small>
                  </div>
                  <ArrowRight size={17} />
                </Link>
              ))}
            </div>
          </section>
        </div>
      </div>
    </main>
  );
}
