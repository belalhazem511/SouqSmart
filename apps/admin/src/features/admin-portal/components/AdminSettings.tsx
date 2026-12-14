"use client";

import { useState } from "react";
import { Icon } from "@souq-smart/ui";
import { getAdminSectionTitle } from "../data/admin-portal.data";
import styles from "../admin-portal.module.css";

import type { AdminSectionContentProps } from "../types/section-props";

import { PortalHeading } from "@souq-smart/ui";
export function AdminSettings({ locale, section, copy }: AdminSectionContentProps) {
  const isRtl = locale === "ar";
  const page = getAdminSectionTitle(locale, section);
  const [displayName, setDisplayName] = useState("SouqSmart");
  const [draftSaved, setDraftSaved] = useState(false);
  return (
    <div className={styles.sectionPage} data-workspace-section={section} data-detail-open={false}>
      <PortalHeading styles={styles} copy={copy} page={page} />
      <section className={styles.panel + " " + styles.settingsPanel}>
        <div className={styles.panelHeading}>
          <div>
            <h2>{copy.settings.title}</h2>
            <p>{copy.settings.description}</p>
          </div>
          <span className={styles.panelIcon}>
            <Icon name="sliders" size={18} />
          </span>
        </div>
        <div className={styles.settingsList}>
          {copy.settings.groups.map((group, index) => (
            <article className={styles.settingRow} key={group.title}>
              <span className={styles.settingIndex}>{String(index + 1).padStart(2, "0")}</span>
              <div className={styles.settingText}>
                <strong>{group.title}</strong>
                <p>{group.detail}</p>
              </div>
              <span
                className={`${styles.settingState} ${group.tone === "success" ? styles.settingConfigured : styles.settingPending}`}
              >
                {group.state}
              </span>
              <Icon name="chevron-right" size={16} />
            </article>
          ))}
        </div>
      </section>
      <section className={styles.panel}>
        <div className={styles.panelHeading}>
          <div>
            <h2>{isRtl ? "مسودة إعدادات العرض" : "Display settings draft"}</h2>
            <p>
              {isRtl
                ? "تعديل محلي لا يغير هوية المنصة المنشورة."
                : "Local edits do not change the published marketplace."}
            </p>
          </div>
        </div>
        <form
          className={styles.operationForm}
          onSubmit={(event) => {
            event.preventDefault();
            setDraftSaved(true);
          }}
        >
          <label>
            <span>{isRtl ? "اسم العرض" : "Display name"}</span>
            <input
              required
              maxLength={80}
              value={displayName}
              onChange={(event) => {
                setDisplayName(event.target.value);
                setDraftSaved(false);
              }}
            />
          </label>
          <div className={styles.operationFooter}>
            <span role="status">
              {draftSaved ? (isRtl ? "تم حفظ المسودة محليًا" : "Draft saved for this session") : ""}
            </span>
            <button className={styles.primaryButton} disabled={!displayName.trim()} type="submit">
              {copy.common.save}
            </button>
          </div>
        </form>
      </section>
      <section className={styles.noticeBar}>
        <Icon name="lock" size={19} />
        <div>
          <strong>
            {isRtl ? "لا توجد سياسات مالية مفعّلة" : "No commercial policy is activated"}
          </strong>
          <p>
            {isRtl
              ? "تظل العمولات والاشتراكات والضرائب والتسويات غير مُعدة حتى اعتماد القرارات المطلوبة."
              : "Commissions, subscriptions, taxes and settlements remain unconfigured until the required decisions are approved."}
          </p>
        </div>
      </section>
    </div>
  );
}
