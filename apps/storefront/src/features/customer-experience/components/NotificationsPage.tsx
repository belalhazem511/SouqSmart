"use client";

import { useState } from "react";
import { Bell, CheckCheck, ClipboardList, Package, Tag } from "lucide-react";
import { useLocale, useTranslations } from "next-intl";
import { sampleNotifications } from "../data/customer-experience.data";
import { CustomerPageHeader } from "./CustomerPageHeader";
import { CustomerSectionNav } from "./CustomerSectionNav";
import { useCustomerServices } from "@/features/customer-services/state/CustomerServicesProvider";
import styles from "../customer-experience.module.css";

const notificationIcons = [Package, ClipboardList, Tag, Bell];

export function NotificationsPage() {
  const t = useTranslations("Account.notifications");
  const locale = useLocale();
  const [notifications, setNotifications] = useState(sampleNotifications);
  const [filter, setFilter] = useState<"all" | "unread">("all");
  const { notificationPreferences, updateNotificationPreferences } = useCustomerServices();
  const unreadCount = notifications.filter((notification) => notification.unread).length;

  return (
    <main className={styles.customerPage}>
      <CustomerPageHeader
        eyebrow={t("eyebrow")}
        title={t("title")}
        description={t("description")}
      />
      <CustomerSectionNav />
      <div className={styles.orderFilters}>
        {(["all", "unread"] as const).map((value) => (
          <button
            key={value}
            type="button"
            aria-pressed={filter === value}
            className={filter === value ? styles.filterChipActive : styles.filterChip}
            onClick={() => setFilter(value)}
          >
            {t(value)}
          </button>
        ))}
      </div>
      <div className={styles.notificationsLayout}>
        <section className={styles.contentPanel}>
          <div className={styles.panelTitleRow}>
            <div>
              <span className={styles.pageEyebrow}>{t("inbox")}</span>
              <h2>{t("unreadCount", { count: unreadCount })}</h2>
            </div>
            <button
              type="button"
              className={styles.textAction}
              onClick={() =>
                setNotifications((current) => current.map((item) => ({ ...item, unread: false })))
              }
            >
              <CheckCheck size={16} /> {t("markAllRead")}
            </button>
          </div>
          <div className={styles.notificationList}>
            {notifications
              .filter((item) => filter === "all" || item.unread)
              .map((notification, index) => {
                const Icon = notificationIcons[index % notificationIcons.length];
                return (
                  <article
                    className={`${styles.notificationRow} ${notification.unread ? styles.notificationUnread : ""}`}
                    key={notification.id}
                  >
                    <span className={styles.notificationIcon}>
                      <Icon size={18} />
                    </span>
                    <div className={styles.notificationCopy}>
                      <strong>{t(`items.${notification.titleKey}`)}</strong>
                      <p>{t(`items.${notification.descriptionKey}`)}</p>
                      <small>
                        {new Date(`${notification.date}T00:00:00`).toLocaleDateString(
                          locale === "ar" ? "ar-EG" : "en-EG",
                        )}
                      </small>
                    </div>
                    {notification.unread && (
                      <button
                        type="button"
                        className={styles.markReadButton}
                        onClick={() =>
                          setNotifications((current) =>
                            current.map((item) =>
                              item.id === notification.id ? { ...item, unread: false } : item,
                            ),
                          )
                        }
                      >
                        {t("markRead")}
                      </button>
                    )}
                  </article>
                );
              })}
          </div>
          <p className={styles.formDisclaimer}>{t("previewNote")}</p>
        </section>
        <aside className={styles.contentPanel}>
          <div className={styles.panelTitleRow}>
            <h2>{t("preferences")}</h2>
          </div>
          {(["orderUpdates", "quotationUpdates", "supportUpdates", "productNews"] as const).map(
            (key) => (
              <label key={key} className={styles.notificationPreference}>
                <span>{t(`preferenceLabels.${key}`)}</span>
                <input
                  type="checkbox"
                  role="switch"
                  checked={notificationPreferences[key]}
                  onChange={(event) =>
                    updateNotificationPreferences({ [key]: event.target.checked })
                  }
                />
              </label>
            ),
          )}
        </aside>
      </div>
    </main>
  );
}
