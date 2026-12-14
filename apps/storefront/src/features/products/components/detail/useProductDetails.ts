"use client";

import { useProductTitle } from "@/features/products/use-product-title";
import { Mic, Smartphone, Cable, Wifi, Hand } from "lucide-react";
import { useEffect, useState } from "react";
import { useLocale, useTranslations } from "next-intl";
import { useRouter } from "@/i18n/navigation";
import { useCustomerExperience } from "@/features/customer-experience/state/CustomerExperienceProvider";
import { getDefaultOffer, type CatalogProduct } from "../../data/products.data";

const switchGallery = ["main", "flat", "back", "room"].map(
  (name) => `/images/products/detail-switch/${name}.webp`,
);
const brandLogos: Record<string, string> = {
  AVATTO: "avatto",
  Aqara: "aqara",
  SONOFF: "sonoff",
  Shelly: "shelly",
};

export function useProductDetails({ product }: { product: CatalogProduct }) {
  const t = useTranslations("Catalog.detail");
  const cardT = useTranslations("Catalog.card");
  const productTitle = useProductTitle();
  const itemT = useTranslations("Catalog.items");
  const specT = useTranslations("Catalog.specs");
  const categoryT = useTranslations("Catalog.categories");
  const locale = useLocale();
  const router = useRouter();
  const { wishlistSlugs, toggleWishlist, addCartItem, addQuotationProduct } =
    useCustomerExperience();
  const offer = getDefaultOffer(product);
  const variants = [...(product.variants ?? [])].sort(
    (a, b) => Number(b.model === product.model) - Number(a.model === product.model),
  );
  const [variantId, setVariantId] = useState(
    variants.find((v) => v.model === product.model)?.id ?? variants[0]?.id ?? "",
  );
  const [color, setColor] = useState(product.colors?.[0] ?? "black");
  const [quantity, setQuantity] = useState(1);
  const [photo, setPhoto] = useState(0);
  const [tab, setTab] = useState<"specifications" | "reviews" | "questions">("specifications");
  const [feedback, setFeedback] = useState(false);
  const [reviewPrompt, setReviewPrompt] = useState(false);
  useEffect(() => {
    if (!feedback) return;
    const timer = setTimeout(() => setFeedback(false), 2000);
    return () => clearTimeout(timer);
  }, [feedback]);
  const [reviewMenu, setReviewMenu] = useState<number | null>(null);
  const variant = variants.find((v) => v.id === variantId);
  const price = variant?.price ?? offer.price;
  const title = productTitle(product, variant);
  const isSwitch = product.slug === "avatto-3-gang-smart-switch";
  const photos = isSwitch ? switchGallery : [product.image];
  const brandLogo = brandLogos[product.brand];
  const wish = wishlistSlugs.includes(product.slug);
  const specs = [
    { key: "brand", value: product.brand },
    { key: "model", value: variant?.model ?? product.model },
    ...product.specs.map((spec) =>
      variant && spec.key === "type" ? { ...spec, value: title } : spec,
    ),
  ];
  const money = (value: number) =>
    locale === "ar"
      ? new Intl.NumberFormat("ar-EG", {
          style: "currency",
          currency: "EGP",
          maximumFractionDigits: 0,
        }).format(value)
      : `EGP ${value.toLocaleString("en-US")}`;
  const reviews = [5, 4];
  const storeSlug = offer.id.split("-")[0];
  const features = [
    { Icon: product.department ? Cable : Wifi, label: product.connectivity },
    ...(isSwitch
      ? [
          { Icon: Hand, label: t("touchControl") },
          { Icon: Mic, label: t("voiceControl") },
          { Icon: Smartphone, label: t("appControl") },
        ]
      : []),
  ];

  function addToCart() {
    if (!offer.inStock) return;
    addCartItem({
      productSlug: product.slug,
      sellerOfferId: offer.id,
      quantity,
      unitPrice: price,
      variantId: variantId || undefined,
      color: product.colors?.length ? color : undefined,
    });
    setFeedback(true);
  }
  function addToQuotation() {
    addQuotationProduct(product.slug);
    router.push("/quotations/new");
  }
  function shiftPhoto(delta: number) {
    setPhoto((current) => (current + delta + photos.length) % photos.length);
  }

  return {
    product,
    t,
    cardT,
    itemT,
    specT,
    categoryT,
    locale,
    toggleWishlist,
    offer,
    variants,
    variantId,
    setVariantId,
    color,
    setColor,
    quantity,
    setQuantity,
    photo,
    setPhoto,
    tab,
    setTab,
    feedback,
    reviewPrompt,
    setReviewPrompt,
    reviewMenu,
    setReviewMenu,
    variant,
    price,
    title,
    isSwitch,
    photos,
    brandLogo,
    wish,
    specs,
    money,
    reviews,
    storeSlug,
    features,
    addToCart,
    addToQuotation,
    shiftPhoto,
  };
}
export type ProductDetailsModel = ReturnType<typeof useProductDetails>;
