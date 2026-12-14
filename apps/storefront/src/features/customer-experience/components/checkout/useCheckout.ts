"use client";

import { useState, type FormEvent } from "react";
import { ArrowLeft, ArrowRight } from "lucide-react";
import { useLocale, useTranslations } from "next-intl";
import { placeDemoOrder } from "@souq-smart/ui";
import { useRouter } from "@/i18n/navigation";
import { groupCartBySeller, selectSeller } from "../../state/seller-cart";
import { useCustomerExperience } from "../../state/CustomerExperienceProvider";

import { validEmail, validPhone, validText } from "../../utils/preview-validation";

export type PaymentMethod = "online" | "cod" | "bank";
export type ShippingMethod = "platform" | "seller" | "confirm";
type Contact = { fullName: string; email: string; phone: string };
type Address = { governorate: string; city: string; address: string };
type Section = "contact" | "address" | "shipping";

export type CheckoutPreviewSeed = { contact: Contact; address: Address; shipping: ShippingMethod };

export function useCheckout({
  seller,
  referenceSeed,
}: { seller?: string; referenceSeed?: CheckoutPreviewSeed } = {}) {
  const t = useTranslations("Checkout");

  const locale = useLocale();
  const NextIcon = locale === "ar" ? ArrowLeft : ArrowRight;
  const router = useRouter();
  const itemLabel = useTranslations("Catalog.items");
  const [orderError, setOrderError] = useState(false);
  const { cartItems, removeCartItem } = useCustomerExperience();
  const [contact, setContact] = useState<Contact>(
    referenceSeed?.contact ?? { fullName: "", email: "", phone: "" },
  );
  const [address, setAddress] = useState<Address>(
    referenceSeed?.address ?? { governorate: "Cairo", city: "", address: "" },
  );
  const [shipping, setShipping] = useState<ShippingMethod>(referenceSeed?.shipping ?? "confirm");
  const [editing, setEditing] = useState<Section | null>(referenceSeed ? null : "contact");
  const [saved, setSaved] = useState({
    contact: !!referenceSeed,
    address: !!referenceSeed,
    shipping: !!referenceSeed,
  });
  const [payment, setPayment] = useState<PaymentMethod>("online");
  const [notes, setNotes] = useState("");
  const [preparedCart, setPreparedCart] = useState<string | null>(null);
  const [showValidation, setShowValidation] = useState(false);
  const contactValid =
    validText(contact.fullName, 120) && validEmail(contact.email) && validPhone(contact.phone);
  const addressValid = validText(address.city, 100) && validText(address.address, 300);

  const { sellerGroups } = groupCartBySeller(cartItems);
  const group = selectSeller(sellerGroups, seller);
  const activeSeller = group?.sellerName;
  const { rows = [], available = false } = group ?? {};
  const cartSignature = JSON.stringify(
    rows.map((row) => [row.item.id, row.item.quantity, row.item.unitPrice]),
  );
  const prepared = preparedCart !== null && preparedCart === cartSignature;
  const completed = [saved.contact, saved.address, saved.shipping, prepared, prepared];
  const activeStep = completed.findIndex((value) => !value);
  const governorateLabel = t(`governorates.${address.governorate.toLowerCase()}`);

  function edit(section: Section) {
    setEditing(section);
    setPreparedCart(null);
    setSaved((current) => ({ ...current, [section]: false }));
  }
  function save(event: FormEvent<HTMLFormElement>, section: Section) {
    event.preventDefault();
    if ((section === "contact" && !contactValid) || (section === "address" && !addressValid)) {
      setShowValidation(true);
      return;
    }
    setSaved((current) => ({ ...current, [section]: true }));
    setEditing(
      section === "contact" && !saved.address
        ? "address"
        : section === "address" && !saved.shipping
          ? "shipping"
          : null,
    );
    setShowValidation(false);
  }
  function placeOrder() {
    if (!prepared || !group || !available) return;
    try {
      placeDemoOrder({
        seller: group.sellerName,
        total: group.subtotal,
        lines: rows.map(({ item, product }) =>
          [
            item.quantity + " × " + itemLabel(product.messageKey + ".title"),
            item.variantId,
            item.color,
          ]
            .filter(Boolean)
            .join(" · "),
        ),
      });
    } catch {
      setOrderError(true);
      return;
    }
    rows.forEach(({ item }) => removeCartItem(item.id));
    router.push("/orders");
  }
  function prepare() {
    if (prepared) return;
    if (
      !saved.contact ||
      !saved.address ||
      !saved.shipping ||
      !available ||
      !contactValid ||
      !addressValid
    ) {
      setShowValidation(true);
      setEditing(
        !saved.contact
          ? "contact"
          : !saved.address
            ? "address"
            : !saved.shipping
              ? "shipping"
              : null,
      );
      return;
    }
    setPreparedCart(cartSignature);
    setShowValidation(false);
  }

  return {
    t,
    NextIcon,
    orderError,
    contact,
    setContact,
    address,
    setAddress,
    shipping,
    setShipping,
    editing,
    saved,
    payment,
    setPayment,
    notes,
    setNotes,
    setPreparedCart,
    showValidation,
    sellerGroups,
    group,
    activeSeller,
    rows,
    available,
    prepared,
    completed,
    activeStep,
    governorateLabel,
    edit,
    save,
    placeOrder,
    prepare,
  };
}
export type CheckoutModel = ReturnType<typeof useCheckout>;
