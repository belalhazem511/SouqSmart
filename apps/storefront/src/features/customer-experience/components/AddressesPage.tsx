"use client";

import { useState, type FormEvent } from "react";
import { MapPin, Plus, Trash2 } from "lucide-react";
import { useTranslations } from "next-intl";
import { CustomerPageHeader } from "./CustomerPageHeader";
import { CustomerSectionNav } from "./CustomerSectionNav";
import styles from "../customer-experience.module.css";

type PreviewAddress = { id: number; label: string; governorate: string; city: string; street: string; building: string };

export function AddressesPage() {
  const t = useTranslations("Account.addresses");
  const [addresses, setAddresses] = useState<PreviewAddress[]>([]);
  const [label, setLabel] = useState("home");
  const [governorate, setGovernorate] = useState("Cairo");
  const [city, setCity] = useState("");
  const [street, setStreet] = useState("");
  const [building, setBuilding] = useState("");

  function addAddress(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    setAddresses((current) => [...current, { id: Date.now(), label, governorate, city, street, building }]);
    setCity(""); setStreet(""); setBuilding("");
  }

  return (
    <main className={styles.customerPage}>
      <CustomerPageHeader eyebrow={t("eyebrow")} title={t("title")} description={t("description")} />
      <CustomerSectionNav />
      <div className={styles.addressLayout}>
        <section className={styles.contentPanel}>
          <div className={styles.panelTitleRow}><div><span className={styles.pageEyebrow}>{t("savedLabel")}</span><h2>{t("savedTitle", { count: addresses.length })}</h2></div></div>
          {addresses.length === 0 ? <div className={styles.inlineEmpty}><MapPin size={22} /><strong>{t("emptyTitle")}</strong><p>{t("emptyDescription")}</p></div> : <div className={styles.addressList}>{addresses.map((address) => <article className={styles.addressCard} key={address.id}><span className={styles.addressIcon}><MapPin size={19} /></span><div><strong>{t(`labels.${address.label}`)}</strong><p>{address.street}, {address.building}, {address.city}, {t(`governorates.${address.governorate.toLowerCase()}`)}</p><small>{t("localOnly")}</small></div><button type="button" className={styles.iconActionDanger} onClick={() => setAddresses((current) => current.filter((item) => item.id !== address.id))} aria-label={t("remove")}><Trash2 size={16} /></button></article>)}</div>}
        </section>
        <form className={styles.formPanel} onSubmit={addAddress}>
          <div className={styles.panelHeading}><span className={styles.panelIcon}><Plus size={19} /></span><div><h2>{t("addTitle")}</h2><p>{t("addDescription")}</p></div></div>
          <div className={styles.formGrid}>
            <label className={styles.formField}><span>{t("label")}</span><select value={label} onChange={(event) => setLabel(event.target.value)}><option value="home">{t("labels.home")}</option><option value="work">{t("labels.work")}</option><option value="other">{t("labels.other")}</option></select></label>
            <label className={styles.formField}><span>{t("governorate")}</span><select value={governorate} onChange={(event) => setGovernorate(event.target.value)}><option value="Cairo">{t("governorates.cairo")}</option><option value="Giza">{t("governorates.giza")}</option><option value="Alexandria">{t("governorates.alexandria")}</option></select></label>
            <label className={styles.formField}><span>{t("city")}</span><input required value={city} onChange={(event) => setCity(event.target.value)} /></label>
            <label className={styles.formField}><span>{t("building")}</span><input value={building} onChange={(event) => setBuilding(event.target.value)} /></label>
            <label className={`${styles.formField} ${styles.formFieldWide}`}><span>{t("street")}</span><input required value={street} onChange={(event) => setStreet(event.target.value)} /></label>
          </div>
          <button type="submit" className={styles.primaryButton}>{t("savePreviewAddress")} <Plus size={16} /></button>
          <p className={styles.formDisclaimer}>{t("localOnly")}</p>
        </form>
      </div>
    </main>
  );
}
