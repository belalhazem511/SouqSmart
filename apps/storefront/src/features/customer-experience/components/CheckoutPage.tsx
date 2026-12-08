"use client";

import { useMemo, useState, type FormEvent } from "react";
import { ArrowRight, Building2, CheckCircle2, CreditCard, LockKeyhole, Truck, Wallet } from "lucide-react";
import { useLocale, useTranslations } from "next-intl";
import { Link } from "@/i18n/navigation";
import { getProductBySlug } from "@/features/products/data/products.data";
import { useCustomerExperience } from "../state/CustomerExperienceProvider";
import { formatPrice } from "../utils/format-price";
import { CustomerPageHeader } from "./CustomerPageHeader";
import styles from "../customer-experience.module.css";

type PaymentMethod = "online" | "cod" | "bank";
type ShippingMethod = "platform" | "seller" | "confirm";

export function CheckoutPage() {
  const t = useTranslations("Checkout");
  const itemT = useTranslations("Catalog.items");
  const locale = useLocale();
  const { cartItems, cartSubtotal } = useCustomerExperience();
  const [fullName, setFullName] = useState("");
  const [email, setEmail] = useState("");
  const [phone, setPhone] = useState("");
  const [governorate, setGovernorate] = useState("Cairo");
  const [city, setCity] = useState("");
  const [address, setAddress] = useState("");
  const [notes, setNotes] = useState("");
  const [shippingMethod, setShippingMethod] = useState<ShippingMethod>("confirm");
  const [paymentMethod, setPaymentMethod] = useState<PaymentMethod>("cod");
  const [previewPrepared, setPreviewPrepared] = useState(false);

  const itemRows = useMemo(() => cartItems.flatMap((item) => {
    const product = getProductBySlug(item.productSlug);
    if (!product) return [];
    const offer = product.offers.find((candidate) => candidate.id === item.sellerOfferId) ?? product.offers[0];
    if (!offer) return [];
    return [{ item, product, offer }];
  }), [cartItems]);

  function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    setPreviewPrepared(true);
  }

  if (itemRows.length === 0) {
    return (
      <main className={styles.customerPage}>
        <CustomerPageHeader eyebrow={t("eyebrow")} title={t("title")} description={t("description")} />
        <section className={styles.emptyState}>
          <span className={styles.emptyStateIcon}><CreditCard size={30} /></span>
          <h2>{t("emptyTitle")}</h2>
          <p>{t("emptyDescription")}</p>
          <Link href="/cart" className={styles.primaryLink}>{t("backToCart")} <ArrowRight size={16} /></Link>
        </section>
      </main>
    );
  }

  return (
    <main className={styles.customerPage}>
      <CustomerPageHeader eyebrow={t("eyebrow")} title={t("title")} description={t("description")} />
      <div className={styles.checkoutSteps} aria-label={t("stepsLabel")}>
        <span className={styles.checkoutStepActive}><b>1</b>{t("steps.delivery")}</span>
        <i />
        <span><b>2</b>{t("steps.payment")}</span>
        <i />
        <span><b>3</b>{t("steps.review")}</span>
      </div>

      <div className={styles.checkoutLayout}>
        <form className={styles.checkoutForm} onSubmit={handleSubmit}>
          <section className={styles.formPanel}>
            <div className={styles.panelHeading}><span className={styles.panelIcon}><Truck size={19} /></span><div><h2>{t("deliveryTitle")}</h2><p>{t("deliveryDescription")}</p></div></div>
            <div className={styles.formGrid}>
              <label className={styles.formField}><span>{t("fullName")}</span><input required value={fullName} onChange={(event) => setFullName(event.target.value)} autoComplete="name" /></label>
              <label className={styles.formField}><span>{t("email")}</span><input required type="email" value={email} onChange={(event) => setEmail(event.target.value)} autoComplete="email" /></label>
              <label className={styles.formField}><span>{t("phone")}</span><input required type="tel" value={phone} onChange={(event) => setPhone(event.target.value)} autoComplete="tel" /></label>
              <label className={styles.formField}><span>{t("governorate")}</span><select value={governorate} onChange={(event) => setGovernorate(event.target.value)}><option value="Cairo">{t("governorates.cairo")}</option><option value="Giza">{t("governorates.giza")}</option><option value="Alexandria">{t("governorates.alexandria")}</option><option value="Other">{t("governorates.other")}</option></select></label>
              <label className={styles.formField}><span>{t("city")}</span><input required value={city} onChange={(event) => setCity(event.target.value)} autoComplete="address-level2" /></label>
              <label className={`${styles.formField} ${styles.formFieldWide}`}><span>{t("address")}</span><input required value={address} onChange={(event) => setAddress(event.target.value)} autoComplete="street-address" /></label>
            </div>
          </section>

          <section className={styles.formPanel}>
            <div className={styles.panelHeading}><span className={styles.panelIcon}><Building2 size={19} /></span><div><h2>{t("shippingTitle")}</h2><p>{t("shippingDescription")}</p></div></div>
            <div className={styles.choiceList}>
              {(["confirm", "platform", "seller"] as const).map((method) => (
                <label className={`${styles.choiceCard} ${shippingMethod === method ? styles.choiceCardActive : ""}`} key={method}>
                  <input type="radio" name="shipping" value={method} checked={shippingMethod === method} onChange={() => setShippingMethod(method)} />
                  <span><strong>{t(`shippingMethods.${method}.title`)}</strong><small>{t(`shippingMethods.${method}.description`)}</small></span>
                </label>
              ))}
            </div>
          </section>

          <section className={styles.formPanel}>
            <div className={styles.panelHeading}><span className={styles.panelIcon}><Wallet size={19} /></span><div><h2>{t("paymentTitle")}</h2><p>{t("paymentDescription")}</p></div></div>
            <div className={styles.paymentGrid}>
              {(["online", "cod", "bank"] as const).map((method) => (
                <label className={`${styles.paymentChoice} ${paymentMethod === method ? styles.paymentChoiceActive : ""}`} key={method}>
                  <input type="radio" name="payment" value={method} checked={paymentMethod === method} onChange={() => setPaymentMethod(method)} />
                  {method === "online" ? <CreditCard size={20} /> : method === "cod" ? <Wallet size={20} /> : <Building2 size={20} />}
                  <strong>{t(`paymentMethods.${method}.title`)}</strong>
                  <small>{t(`paymentMethods.${method}.description`)}</small>
                </label>
              ))}
            </div>
            <label className={styles.formField}><span>{t("orderNotes")}</span><textarea rows={3} value={notes} onChange={(event) => setNotes(event.target.value)} placeholder={t("orderNotesPlaceholder")} /></label>
          </section>

          <div className={styles.registrationGate}>
            <LockKeyhole size={19} />
            <div><strong>{t("registrationTitle")}</strong><p>{t("registrationDescription")}</p></div>
          </div>
          <button className={styles.primaryButton} type="submit">{t("preparePreview")}</button>
          {previewPrepared && (
            <div className={styles.inlineSuccess} role="status">
              <CheckCircle2 size={19} />
              <div><strong>{t("previewReadyTitle")}</strong><p>{t("previewReadyDescription", { name: fullName, city, governorate, payment: t(`paymentMethods.${paymentMethod}.title`) })}</p></div>
            </div>
          )}
          <p className={styles.formDisclaimer}>{t("noSubmissionNotice")}</p>
        </form>

        <aside className={styles.summaryCard}>
          <h2>{t("summaryTitle")}</h2>
          <span className={styles.summaryMeta}>{t("parentOrderNote", { sellers: new Set(itemRows.map((row) => row.offer.sellerName)).size })}</span>
          <div className={styles.checkoutItemList}>
            {itemRows.map(({ item, product, offer }) => (
              <div className={styles.checkoutItem} key={item.id}>
                <span className={styles.checkoutItemQuantity}>{item.quantity}</span>
                <div><strong>{itemT(`${product.messageKey}.title`)}</strong><small>{offer.sellerName}</small></div>
                <b>{formatPrice(item.unitPrice * item.quantity, locale)}</b>
              </div>
            ))}
          </div>
          <div className={styles.summaryRow}><span>{t("subtotal")}</span><strong>{formatPrice(cartSubtotal, locale)}</strong></div>
          <div className={styles.summaryRow}><span>{t("shipping")}</span><span>{t("calculatedAfterValidation")}</span></div>
          <div className={styles.summaryRow}><span>{t("taxes")}</span><span>{t("calculatedAfterValidation")}</span></div>
          <div className={styles.summaryTotal}><span>{t("estimatedTotal")}</span><strong>{formatPrice(cartSubtotal, locale)}</strong></div>
          <p className={styles.summaryFootnote}>{t("totalsNote")}</p>
          <div className={styles.summaryTrust}><LockKeyhole size={16} /><span>{t("secureDataNote")}</span></div>
        </aside>
      </div>
    </main>
  );
}
