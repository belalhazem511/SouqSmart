"use client";

import { useState, type FormEvent } from "react";
import {
  Bell,
  CheckCircle2,
  CircleHelp,
  Globe2,
  LockKeyhole,
  ShieldCheck,
  Trash2,
  UserRound,
} from "lucide-react";
import { useLocale, useTranslations } from "next-intl";
import { Link, usePathname, useRouter } from "@/i18n/navigation";
import type { AppLocale } from "@/i18n/routing";
import { CustomerPageHeader } from "@/components/customer/CustomerPageHeader";
import { CustomerSectionNav } from "@/components/customer/CustomerSectionNav";
import { useCustomerServices } from "../state/CustomerServicesProvider";
import styles from "../customer-services.module.css";

export function AccountSettingsPage() {
  const t = useTranslations("Account.settings");
  const locale = useLocale() as AppLocale;
  const pathname = usePathname();
  const router = useRouter();
  const {
    profile,
    notificationPreferences,
    tickets,
    returnRequests,
    isHydrated,
    updateProfile,
    updateNotificationPreferences,
    clearPreviewData,
  } = useCustomerServices();

  const [saved, setSaved] = useState(false);
  const [showClearConfirmation, setShowClearConfirmation] = useState(false);

  function handleSave(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    updateProfile(profile);
    setSaved(true);
  }

  function changeLocale(nextLocale: AppLocale) {
    updateProfile({ preferredLanguage: nextLocale });
    router.replace(pathname, { locale: nextLocale });
  }

  const preferences = [
    {
      key: "orderUpdates",
      title: t("notifications.orderUpdates.title"),
      description: t("notifications.orderUpdates.description"),
      checked: notificationPreferences.orderUpdates,
      toggle: () =>
        updateNotificationPreferences({ orderUpdates: !notificationPreferences.orderUpdates }),
    },
    {
      key: "quotationUpdates",
      title: t("notifications.quotationUpdates.title"),
      description: t("notifications.quotationUpdates.description"),
      checked: notificationPreferences.quotationUpdates,
      toggle: () =>
        updateNotificationPreferences({
          quotationUpdates: !notificationPreferences.quotationUpdates,
        }),
    },
    {
      key: "supportUpdates",
      title: t("notifications.supportUpdates.title"),
      description: t("notifications.supportUpdates.description"),
      checked: notificationPreferences.supportUpdates,
      toggle: () =>
        updateNotificationPreferences({ supportUpdates: !notificationPreferences.supportUpdates }),
    },
    {
      key: "productNews",
      title: t("notifications.productNews.title"),
      description: t("notifications.productNews.description"),
      checked: notificationPreferences.productNews,
      toggle: () =>
        updateNotificationPreferences({ productNews: !notificationPreferences.productNews }),
    },
  ] as const;

  return (
    <main className={styles.page}>
      <CustomerPageHeader
        eyebrow={t("eyebrow")}
        title={t("title")}
        description={t("description")}
      />
      <CustomerSectionNav />

      <div className={styles.settingsLayout}>
        <div className={styles.settingsStack}>
          <form className={styles.panel} onSubmit={handleSave}>
            <div className={styles.panelHeading}>
              <div>
                <h2>{t("profile.title")}</h2>
                <p>{t("profile.description")}</p>
              </div>
              <UserRound size={19} />
            </div>

            <div className={styles.fieldGrid}>
              <label className={`${styles.field} ${styles.fieldWide}`}>
                <span>{t("profile.fullName")}</span>
                <input
                  autoComplete="name"
                  value={profile.fullName}
                  onChange={(event) => {
                    updateProfile({ fullName: event.target.value });
                    setSaved(false);
                  }}
                />
              </label>

              <label className={styles.field}>
                <span>{t("profile.email")}</span>
                <input
                  type="email"
                  autoComplete="email"
                  value={profile.email}
                  onChange={(event) => {
                    updateProfile({ email: event.target.value });
                    setSaved(false);
                  }}
                />
              </label>

              <label className={styles.field}>
                <span>{t("profile.phone")}</span>
                <input
                  type="tel"
                  autoComplete="tel"
                  value={profile.phone}
                  onChange={(event) => {
                    updateProfile({ phone: event.target.value });
                    setSaved(false);
                  }}
                />
              </label>

              <label className={styles.field}>
                <span>{t("profile.governorate")}</span>
                <select
                  value={profile.governorate}
                  onChange={(event) => {
                    updateProfile({ governorate: event.target.value });
                    setSaved(false);
                  }}
                >
                  <option value="Cairo">{t("profile.governorates.cairo")}</option>
                  <option value="Giza">{t("profile.governorates.giza")}</option>
                  <option value="Alexandria">{t("profile.governorates.alexandria")}</option>
                  <option value="Other">{t("profile.governorates.other")}</option>
                </select>
              </label>

              <label className={styles.field}>
                <span>{t("profile.city")}</span>
                <input
                  value={profile.city}
                  onChange={(event) => {
                    updateProfile({ city: event.target.value });
                    setSaved(false);
                  }}
                />
              </label>
            </div>

            <div className={styles.buttonRow}>
              <button type="submit" className={styles.primaryButton}>
                {t("profile.save")}
              </button>
              {saved && (
                <span className={styles.notice} role="status">
                  <CheckCircle2 size={15} />
                  {t("profile.saved")}
                </span>
              )}
            </div>
            <p className={styles.fieldHint}>{t("localOnly")}</p>
          </form>

          <section className={styles.panel}>
            <div className={styles.panelHeading}>
              <div>
                <h2>{t("notifications.title")}</h2>
                <p>{t("notifications.description")}</p>
              </div>
              <Bell size={19} />
            </div>

            <div className={styles.preferenceList}>
              {preferences.map((preference) => (
                <div className={styles.preferenceRow} key={preference.key}>
                  <span>
                    <strong>{preference.title}</strong>
                    <small>{preference.description}</small>
                  </span>
                  <button
                    type="button"
                    role="switch"
                    aria-checked={preference.checked}
                    aria-label={preference.title}
                    className={styles.switch}
                    onClick={preference.toggle}
                  />
                </div>
              ))}
            </div>
            <p className={styles.fieldHint}>{t("notifications.localOnly")}</p>
          </section>
        </div>

        <aside className={styles.settingsStack}>
          <section className={styles.panel}>
            <div className={styles.panelHeading}>
              <div>
                <h2>{t("language.title")}</h2>
                <p>{t("language.description")}</p>
              </div>
              <Globe2 size={19} />
            </div>
            <label className={styles.field}>
              <span>{t("language.label")}</span>
              <select
                value={profile.preferredLanguage ?? locale}
                onChange={(event) => changeLocale(event.target.value as AppLocale)}
              >
                <option value="en">{t("language.english")}</option>
                <option value="ar">{t("language.arabic")}</option>
              </select>
            </label>
          </section>

          <section className={styles.panel}>
            <div className={styles.panelHeading}>
              <div>
                <h2>{t("security.title")}</h2>
                <p>{t("security.description")}</p>
              </div>
              <LockKeyhole size={19} />
            </div>
            <div className={styles.buttonRow}>
              <Link href="/account/security" className={styles.secondaryButton}>
                <ShieldCheck size={15} />
                {t("security.open")}
              </Link>
              <Link href="/auth/login" className={styles.textLink}>
                {t("security.signIn")}
              </Link>
            </div>
          </section>

          <section className={styles.panel}>
            <div className={styles.panelHeading}>
              <div>
                <h2>{t("help.title")}</h2>
                <p>{t("help.description")}</p>
              </div>
              <CircleHelp size={19} />
            </div>
            <div className={styles.buttonRow}>
              <Link href="/help" className={styles.textLink}>
                {t("help.openHelp")}
              </Link>
              <Link href="/support" className={styles.textLink}>
                {t("help.contact")}
              </Link>
            </div>
          </section>

          <section className={`${styles.panel} ${styles.dangerPanel}`}>
            <div className={styles.panelHeading}>
              <div>
                <h2>{t("clear.title")}</h2>
                <p>
                  {t("clear.description", {
                    tickets: tickets.length,
                    returns: returnRequests.length,
                  })}
                </p>
              </div>
              <Trash2 size={19} />
            </div>

            {!showClearConfirmation ? (
              <button
                type="button"
                className={styles.dangerButton}
                onClick={() => setShowClearConfirmation(true)}
              >
                <Trash2 size={15} />
                {t("clear.action")}
              </button>
            ) : (
              <div className={styles.settingsStack}>
                <p className={styles.fieldHint}>{t("clear.confirmation")}</p>
                <div className={styles.buttonRow}>
                  <button
                    type="button"
                    className={styles.dangerButton}
                    onClick={() => {
                      clearPreviewData();
                      setShowClearConfirmation(false);
                      setSaved(false);
                    }}
                  >
                    {t("clear.confirm")}
                  </button>
                  <button
                    type="button"
                    className={styles.secondaryButton}
                    onClick={() => setShowClearConfirmation(false)}
                  >
                    {t("clear.cancel")}
                  </button>
                </div>
              </div>
            )}
          </section>

          <p className={styles.fieldHint}>
            {isHydrated ? t("localDataReady") : t("loadingLocalData")}
          </p>
        </aside>
      </div>
    </main>
  );
}
