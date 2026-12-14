import type { CatalogProduct } from "./products.data";

// Header suggestions and full search use the same fields and matching rules.
export function matchesQuery(
  product: CatalogProduct,
  query: string,
  translate: (key: string) => string,
) {
  const text = [
    product.brand,
    product.model,
    product.slug,
    product.connectivity,
    translate("Market." + (product.department ?? "smart")),
    translate("Catalog.categories." + product.category),
    translate("Catalog.items." + product.messageKey + ".title"),
    translate("Catalog.items." + product.messageKey + ".description"),
    ...product.offers.map((offer) => offer.sellerName),
  ]
    .join(" ")
    .toLowerCase();
  return query
    .trim()
    .toLowerCase()
    .split(/\s+/)
    .every((word) => text.includes(word));
}
