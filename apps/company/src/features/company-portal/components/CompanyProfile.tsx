"use client";

import { useState } from "react";
import { Icon } from "@souq-smart/ui";
import { getCompanySectionTitle } from "../data/company-portal.data";
import styles from "../company-portal.module.css";

import type { CompanySectionContentProps } from "../types/section-props";

import { PortalHeading } from "@souq-smart/ui";
import { StatusPill, Toast } from "./CompanyFeedback";
export function CompanyProfile({ locale, copy, section }: CompanySectionContentProps) {
  const isRtl = locale === "ar";
  const page = getCompanySectionTitle(locale, section);
  const [toast, setToast] = useState("");
  const [sellingActive, setSellingActive] = useState(true);
  const [publicName, setPublicName] = useState<string>(copy.profile.publicName);
  const [email, setEmail] = useState<string>(copy.profile.email);
  const [phone, setPhone] = useState<string>(copy.profile.phone);
  const [address, setAddress] = useState<string>(copy.profile.address);
  return (
    <div className={styles.sectionPage}>
      <PortalHeading styles={styles} copy={copy} page={page} />
      <div className={styles.profileLayout}>
        <section className={styles.panel}>
          <div className={styles.panelHeading}>
            <div>
              <h2>{copy.profile.generalTitle}</h2>
              <p>{copy.profile.generalDescription}</p>
            </div>
            <span className={styles.panelIcon}>
              <Icon name="building-2" size={18} />
            </span>
          </div>
          <form
            className={styles.profileForm}
            onSubmit={(event) => {
              event.preventDefault();
              setToast(
                isRtl
                  ? "تم حفظ بيانات الملف في المعاينة المحلية"
                  : "Profile changes saved in the local preview",
              );
            }}
          >
            <label>
              <span>{isRtl ? "اسم العرض" : "Public company name"}</span>
              <input value={publicName} onChange={(event) => setPublicName(event.target.value)} />
            </label>
            <div className={styles.formTwoColumns}>
              <label>
                <span>{isRtl ? "البريد الإلكتروني" : "Email address"}</span>
                <input
                  type="email"
                  value={email}
                  onChange={(event) => setEmail(event.target.value)}
                />
              </label>
              <label>
                <span>{isRtl ? "رقم الهاتف" : "Phone number"}</span>
                <input value={phone} onChange={(event) => setPhone(event.target.value)} />
              </label>
            </div>
            <label>
              <span>{isRtl ? "العنوان" : "Company address"}</span>
              <input value={address} onChange={(event) => setAddress(event.target.value)} />
            </label>
            <div className={styles.formFoot}>
              <span>
                {isRtl
                  ? "التعديلات العامة لا تغيّر البيانات القانونية."
                  : "General edits do not change legal identity details."}
              </span>
              <button className={styles.primaryButton} type="submit">
                <Icon name="save" size={15} />
                {copy.common.save}
              </button>
            </div>
          </form>
        </section>
        <section className={styles.panel}>
          <div className={styles.panelHeading}>
            <div>
              <h2>{copy.profile.legalTitle}</h2>
              <p>{copy.profile.legalDescription}</p>
            </div>
            <span className={styles.reviewBadge}>
              <Icon name="file-check" size={14} />
              {isRtl ? "تحتاج مراجعة" : "Review required"}
            </span>
          </div>
          <div className={styles.legalFacts}>
            <div>
              <small>{isRtl ? "الاسم القانوني" : "Legal company name"}</small>
              <strong>{copy.profile.legalName}</strong>
            </div>
            <div>
              <small>{isRtl ? "الرقم الضريبي" : "Tax ID"}</small>
              <strong>{copy.profile.taxId}</strong>
            </div>
            <div>
              <small>{isRtl ? "حالة الاعتماد" : "Verification status"}</small>
              <StatusPill status="active" label={isRtl ? "بائع معتمد" : "Seller approved"} />
            </div>
          </div>
          <button
            className={styles.outlineButton}
            type="button"
            onClick={() =>
              setToast(
                isRtl
                  ? "تم تجهيز طلب تغيير قانوني للمراجعة في المعاينة"
                  : "Legal change request prepared in preview",
              )
            }
          >
            <Icon name="file-text" size={15} />
            {isRtl ? "طلب تعديل البيانات القانونية" : "Request legal information change"}
          </button>
          <div className={styles.brandManagement}>
            <div>
              <strong>{isRtl ? "العلامات التجارية المعتمدة" : "Approved brands"}</strong>
              <small>
                {isRtl
                  ? "اختر من العلامات المعتمدة أو اطلب إضافة علامة جديدة."
                  : "Use approved brands or prepare a request for a new brand."}
              </small>
            </div>
            <div className={styles.brandChipList}>
              {copy.profile.supportedBrands.map((brand) => (
                <span className={styles.brandChip} key={brand}>
                  {brand}
                  <Icon name="badge-check" size={12} />
                </span>
              ))}
            </div>
            <div>
              <strong>{isRtl ? "أنشطة الشركة" : "Company activities"}</strong>
              <div className={styles.brandChipList}>
                {copy.profile.companyActivities.map((activity) => (
                  <span className={styles.activityChip} key={activity}>
                    {activity}
                  </span>
                ))}
              </div>
            </div>
            <button
              className={styles.outlineButton}
              type="button"
              onClick={() =>
                setToast(
                  isRtl
                    ? "تم تجهيز طلب إضافة علامة تجارية في المعاينة فقط"
                    : "Brand addition request prepared in preview only",
                )
              }
            >
              <Icon name="plus" size={14} />
              {isRtl ? "طلب إضافة علامة" : "Request a brand"}
            </button>
          </div>
        </section>
        <section className={`${styles.panel} ${styles.profileWidePanel}`}>
          <div className={styles.panelHeading}>
            <div>
              <h2>{copy.profile.sellingTitle}</h2>
              <p>{copy.profile.sellingDescription}</p>
            </div>
            <StatusPill
              status={sellingActive ? "active" : "paused"}
              label={sellingActive ? copy.status.active : copy.status.paused}
            />
          </div>
          <div className={styles.sellingControl}>
            <span className={styles.sellingControlIcon}>
              <Icon name="store" size={18} />
            </span>
            <div>
              <strong>
                {sellingActive
                  ? isRtl
                    ? "البيع مفعّل"
                    : "Selling is active"
                  : isRtl
                    ? "البيع متوقف مؤقتًا"
                    : "Selling is paused"}
              </strong>
              <small>
                {isRtl
                  ? "هذا التغيير محلي داخل المعاينة فقط."
                  : "This change is local to the preview only."}
              </small>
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
              {sellingActive ? copy.profile.pauseSales : copy.profile.resumeSales}
            </button>
          </div>
        </section>
        <section className={`${styles.panel} ${styles.profileWidePanel}`}>
          <div className={styles.panelHeading}>
            <div>
              <h2>{copy.profile.installTitle}</h2>
              <p>{copy.profile.installDescription}</p>
            </div>
            <StatusPill status="paused" label={copy.profile.installState} />
          </div>
          <div className={styles.installationInfo}>
            <Icon name="shield-check" size={19} />
            <span>
              {isRtl
                ? "لا يمكن تفعيل خدمات التركيب من إعدادات البائع العامة. يلزم اعتماد منفصل لمقدم الخدمة."
                : "Installation cannot be enabled from general seller settings. Separate service-provider approval is required."}
            </span>
          </div>
        </section>
      </div>
      {toast && (
        <Toast message={toast} onClose={() => setToast("")} closeLabel={copy.common.close} />
      )}
    </div>
  );
}
