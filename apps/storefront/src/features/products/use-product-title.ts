import { useTranslations } from "next-intl";
import type { CatalogProduct, ProductVariant } from "./data/products.data";

// A selected variant replaces the default size shown in the catalog.
export function useProductTitle() {
  const t = useTranslations("Catalog");
  return (product: CatalogProduct, variant?: ProductVariant) => {
    const key = product.messageKey;
    if (!variant) return t(`items.${key}.title`);
    return t("detail.variantTitle", {
      name: t(`items.${key}.baseTitle`),
      variant: t(`detail.variantNames.${variant.labelKey}`),
    });
  };
}
