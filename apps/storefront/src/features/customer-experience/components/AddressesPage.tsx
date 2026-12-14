"use client";

import { useRef, useState, type FormEvent } from "react";
import { Building2, House, MapPin, Pencil, Phone, Plus, Save, Trash2 } from "lucide-react";
import { useTranslations } from "next-intl";
import { Link } from "@/i18n/navigation";
import { usePreviewAddresses, type PreviewAddress } from "../state/preview-addresses";
import styles from "./account-reference.module.css";

const blank = (): PreviewAddress => ({
  id: "",
  label: "home",
  governorate: "Cairo",
  city: "",
  street: "",
  building: "",
  floor: "",
  phone: "",
  isDefault: false,
});
export function AddressesPage() {
  const t = useTranslations("Account.addresses");
  const accountT = useTranslations("Account");
  const { addresses, save, remove } = usePreviewAddresses();
  const [draft, setDraft] = useState(blank);
  const formRef = useRef<HTMLFormElement>(null);
  const patch = <K extends keyof PreviewAddress>(key: K, value: PreviewAddress[K]) =>
    setDraft((current) => ({ ...current, [key]: value }));
  function submit(e: FormEvent<HTMLFormElement>) {
    e.preventDefault();
    save({
      ...draft,
      id:
        draft.id ||
        (typeof crypto !== "undefined" && "randomUUID" in crypto
          ? crypto.randomUUID()
          : String(Date.now())),
      isDefault: draft.isDefault || addresses.length === 0,
    });
    setDraft(blank());
  }
  function begin(address?: PreviewAddress) {
    setDraft(address ? { ...address } : blank());
    formRef.current?.scrollIntoView({ block: "nearest", behavior: "auto" });
    formRef.current?.querySelector<HTMLInputElement>("input")?.focus();
  }
  return (
    <main className={styles.page}>
      <nav className={styles.breadcrumb}>
        <Link href="/">
          <House size={16} />
        </Link>
        <span>›</span>
        <Link href="/account">{accountT("title")}</Link>
        <span>›</span>
        <strong>{t("title")}</strong>
      </nav>
      <header className={styles.heading}>
        <span className={styles.headingIcon}>
          <MapPin size={32} />
        </span>
        <div>
          <h1>{t("title")}</h1>
          <p>{t("description")}</p>
        </div>
      </header>
      <div className={styles.addressGrid}>
        <section className={styles.panel}>
          <header className={styles.panelHeader}>
            <h2>{t("reference.yourAddresses", { count: addresses.length })}</h2>
            <button type="button" className={styles.primary} onClick={() => begin()}>
              <Plus size={17} />
              {t("reference.addNew")}
            </button>
          </header>
          {addresses.length === 0 ? (
            <div className={styles.empty}>
              <MapPin size={32} />
              <strong>{t("emptyTitle")}</strong>
              <p>{t("emptyDescription")}</p>
            </div>
          ) : (
            <div className={styles.addressList}>
              {addresses.map((address) => {
                const Icon = address.label === "work" ? Building2 : House;
                return (
                  <article className={styles.addressCard} key={address.id}>
                    <span className={styles.addressIcon}>
                      <Icon size={30} />
                    </span>
                    <div className={styles.addressCopy}>
                      <h3>
                        {t(`labels.${address.label}`)}
                        {address.isDefault && <small>{t("reference.default")}</small>}
                      </h3>
                      <p>
                        <MapPin size={18} />
                        <span>
                          {address.city}, {t(`governorates.${address.governorate.toLowerCase()}`)}
                          <br />
                          {address.street} · {address.building}
                          {address.floor ? ` · ${t("reference.floor")} ${address.floor}` : ""}
                        </span>
                      </p>
                      {address.phone && (
                        <p>
                          <Phone size={17} />
                          {address.phone}
                        </p>
                      )}
                    </div>
                    <div className={styles.addressActions}>
                      <button
                        type="button"
                        className={styles.secondary}
                        onClick={() => begin(address)}
                      >
                        <Pencil size={15} />
                        {t("reference.edit")}
                      </button>
                      <button
                        type="button"
                        className={styles.secondary}
                        onClick={() => {
                          remove(address.id);
                          if (draft.id === address.id) setDraft(blank());
                        }}
                      >
                        <Trash2 size={16} />
                        {t("reference.delete")}
                      </button>
                    </div>
                  </article>
                );
              })}
            </div>
          )}
        </section>
        <form className={`${styles.panel} ${styles.addressForm}`} ref={formRef} onSubmit={submit}>
          <h2>{t("reference.addEdit")}</h2>
          <fieldset className={styles.field}>
            <legend>{t("label")}</legend>
            <div className={styles.typeGrid}>
              {(["home", "work", "other"] as const).map((label) => (
                <label key={label}>
                  <input
                    type="radio"
                    name="address-type"
                    checked={draft.label === label}
                    onChange={() => patch("label", label)}
                  />
                  {label === "work" ? <Building2 size={20} /> : <House size={20} />}{" "}
                  {t(`labels.${label}`)}
                </label>
              ))}
            </div>
          </fieldset>
          <label className={styles.field}>
            {t("governorate")}
            <select
              value={draft.governorate}
              onChange={(e) => patch("governorate", e.target.value)}
            >
              {["Cairo", "Giza", "Alexandria"].map((g) => (
                <option key={g} value={g}>
                  {t(`governorates.${g.toLowerCase()}`)}
                </option>
              ))}
            </select>
          </label>
          <label className={styles.field}>
            {t("city")}
            <input required value={draft.city} onChange={(e) => patch("city", e.target.value)} />
          </label>
          <label className={styles.field}>
            {t("street")}
            <input
              required
              value={draft.street}
              onChange={(e) => patch("street", e.target.value)}
            />
          </label>
          <div className={styles.twoFields}>
            <label className={styles.field}>
              {t("building")}
              <input value={draft.building} onChange={(e) => patch("building", e.target.value)} />
            </label>
            <label className={styles.field}>
              {t("reference.floor")}
              <input value={draft.floor} onChange={(e) => patch("floor", e.target.value)} />
            </label>
          </div>
          <label className={styles.field}>
            {t("reference.phone")}
            <input
              type="tel"
              value={draft.phone}
              onChange={(e) => patch("phone", e.target.value)}
              placeholder="+20"
            />
          </label>
          <label className={styles.check}>
            <input
              type="checkbox"
              checked={draft.isDefault}
              onChange={(e) => patch("isDefault", e.target.checked)}
            />
            {t("reference.setDefault")}
          </label>
          <button type="submit" className={styles.primary}>
            <Save size={18} />
            {t("reference.save")}
          </button>
          <p className={styles.note}>{t("localOnly")}</p>
        </form>
      </div>
    </main>
  );
}
