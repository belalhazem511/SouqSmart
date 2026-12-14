"use client";

import { getDefaultOffer, type CatalogProduct } from "../../data/products.data";

export function getPreferredOffer(product: CatalogProduct, preferredSeller?: string) {
  return (
    product.offers.find((offer) => offer.sellerName === preferredSeller) ?? getDefaultOffer(product)
  );
}
