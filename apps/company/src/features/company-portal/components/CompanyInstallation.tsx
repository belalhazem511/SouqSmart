"use client";

import { companyRecords, getCompanySectionTitle } from "../data/company-portal.data";
import styles from "../company-portal.module.css";

import type { CompanySectionContentProps } from "../types/section-props";

import { Icon, PortalHeading, RecordsTable, filterRecords } from "@souq-smart/ui";
import { StatusPill } from "./CompanyFeedback";
export function CompanyInstallation({ locale, copy, section, query }: CompanySectionContentProps) {
  const isRtl = locale === "ar";
  const page = getCompanySectionTitle(locale, section);
  const filteredRecords = filterRecords(companyRecords[locale].installation, query, "", "all");
  return (
    <div className={styles.sectionPage}>
      <PortalHeading styles={styles} copy={copy} page={page} />
      <section className={styles.installGate}>
        <div className={styles.installGateIcon}>
          <Icon name="shield-check" size={25} />
        </div>
        <div className={styles.installGateCopy}>
          <span className={styles.gateBadge}>
            <Icon name="lock" size={13} />
            {copy.profile.installState}
          </span>
          <h2>{copy.installGate.title}</h2>
          <p>{copy.installGate.description}</p>
        </div>
        <div className={styles.gateChecklist}>
          {copy.installGate.items.map((item, index) => (
            <div key={item}>
              <span>{String(index + 1).padStart(2, "0")}</span>
              {item}
            </div>
          ))}
        </div>
      </section>
      <section className={`${styles.panel} ${styles.tablePanel}`}>
        <div className={styles.panelHeading}>
          <div>
            <h2>{isRtl ? "طلبات التركيب التوضيحية" : "Illustrative installation requests"}</h2>
            <p>
              {isRtl
                ? "للعرض فقط، لا يمكن جدولة أو تنفيذ أي مهمة قبل اعتماد مقدم الخدمة."
                : "Read-only examples. Scheduling and fulfillment remain unavailable until provider approval."}
            </p>
          </div>
          <StatusPill status="paused" label={copy.profile.installState} />
        </div>
        <RecordsTable styles={styles} records={filteredRecords} locale={locale} copy={copy} />
      </section>
      <section className={styles.noticeBar}>
        <Icon name="info" size={19} />
        <div>
          <strong>{copy.common.preview}</strong>
          <p>{copy.common.sampleNotice}</p>
        </div>
      </section>
    </div>
  );
}
