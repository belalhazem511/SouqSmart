"use client";

import { useState } from "react";
import { Icon } from "@souq-smart/ui";
import { getCompanySectionTitle } from "../data/company-portal.data";
import styles from "../company-portal.module.css";

import type { CompanySectionContentProps } from "../types/section-props";

import { PortalHeading } from "@souq-smart/ui";
const chartHeights = [34, 49, 43, 61, 73, 68, 86];

function StatCard({
  icon,
  label,
  value,
  delta,
  note,
  index,
}: {
  icon: "file-text" | "shopping-bag" | "package" | "alert-circle";
  label: string;
  value: string;
  delta: string;
  note: string;
  index: number;
}) {
  return (
    <article className={styles.statCard} style={{ animationDelay: `${index * 45}ms` }}>
      <div className={styles.statTop}>
        <span className={styles.statIcon}>
          <Icon name={icon} size={19} />
        </span>
        <span className={index === 3 ? styles.statWarning : styles.statDelta}>{delta}</span>
      </div>
      <div className={styles.statValue}>{value}</div>
      <div className={styles.statLabel}>{label}</div>
      <div className={styles.statNote}>{note}</div>
    </article>
  );
}

import { Toast } from "./CompanyFeedback";
export function CompanyOverview({ locale, copy, section }: CompanySectionContentProps) {
  const isRtl = locale === "ar";
  const page = getCompanySectionTitle(locale, section);
  const [toast, setToast] = useState("");
  const [sellingActive, setSellingActive] = useState(true);
  return (
    <div className={styles.sectionPage}>
      <PortalHeading styles={styles} copy={copy} page={page} />
      <div className={styles.statsGrid}>
        {copy.stats.map((stat, index) => (
          <StatCard
            key={stat.label}
            icon={(["file-text", "shopping-bag", "package", "alert-circle"] as const)[index]}
            {...stat}
            index={index}
          />
        ))}
      </div>
      <div className={styles.dashboardGrid}>
        <section className={`${styles.panel} ${styles.chartPanel}`}>
          <div className={styles.panelHeading}>
            <div>
              <h2>{copy.chartTitle}</h2>
              <p>{copy.chartSubtitle}</p>
            </div>
            <span className={styles.selectLike}>
              <Icon name="calendar" size={15} />
              {isRtl ? "آخر 7 أشهر" : "Last 7 months"}
              <Icon name="chevron-down" size={14} />
            </span>
          </div>
          <div className={styles.chartLegend}>
            <span>
              <i />
              {copy.chartLegend}
            </span>
            <strong>
              128 <small>+9.4%</small>
            </strong>
          </div>
          <div className={styles.barChart} role="img" aria-label={copy.chartSubtitle}>
            {chartHeights.map((height, index) => (
              <div className={styles.barGroup} key={copy.months[index]}>
                <div className={styles.barTrack}>
                  <span className={styles.barFill} style={{ height: `${height}%` }} />
                </div>
                <small>{copy.months[index]}</small>
              </div>
            ))}
          </div>
        </section>
        <section className={`${styles.panel} ${styles.activityPanel}`}>
          <div className={styles.panelHeading}>
            <div>
              <h2>{copy.attentionTitle}</h2>
              <p>
                {isRtl
                  ? "أحدث الفرص والتنبيهات التشغيلية"
                  : "Latest opportunities and operational alerts"}
              </p>
            </div>
            <span className={styles.panelIcon}>
              <Icon name="activity" size={18} />
            </span>
          </div>
          <div className={styles.activityList}>
            {copy.attention.map((item) => (
              <article className={styles.activityItem} key={item.title}>
                <span className={`${styles.activityMarker} ${styles[`activity_${item.tone}`]}`} />
                <div>
                  <strong>{item.title}</strong>
                  <p>{item.detail}</p>
                  <small>{item.time}</small>
                </div>
              </article>
            ))}
          </div>
          <div className={styles.activityFoot}>
            <span>
              {isRtl ? "كل البيانات المعروضة تجريبية" : "All displayed activity is sample data"}
            </span>
            <Icon name="arrow-up-right" size={15} />
          </div>
        </section>
      </div>
      <section className={styles.sellingStatusCard}>
        <span className={styles.sellingStatusIcon}>
          <Icon name="store" size={19} />
        </span>
        <div>
          <strong>{isRtl ? "حالة استقبال المبيعات" : "Selling availability"}</strong>
          <p>
            {sellingActive
              ? isRtl
                ? "الشركة تستقبل طلبات بيع جديدة في هذه المعاينة."
                : "The company is accepting new sales in this preview."
              : isRtl
                ? "تم إيقاف استقبال مبيعات جديدة في هذه المعاينة."
                : "New sales are paused in this preview."}
          </p>
        </div>
        <button
          className={sellingActive ? styles.pauseButton : styles.resumeButton}
          type="button"
          onClick={() => {
            setSellingActive((active) => !active);
            setToast(
              isRtl
                ? "تم تحديث حالة البيع في المعاينة فقط"
                : "Selling status changed in preview only",
            );
          }}
        >
          <Icon name={sellingActive ? "pause" : "check"} size={15} />
          {sellingActive ? copy.profile.pauseSales : copy.profile.resumeSales}
        </button>
      </section>
      <section className={styles.noticeBar}>
        <Icon name="info" size={19} />
        <div>
          <strong>{copy.common.preview}</strong>
          <p>{copy.common.sampleNotice}</p>
        </div>
      </section>
      {toast && (
        <Toast message={toast} onClose={() => setToast("")} closeLabel={copy.common.close} />
      )}
    </div>
  );
}
