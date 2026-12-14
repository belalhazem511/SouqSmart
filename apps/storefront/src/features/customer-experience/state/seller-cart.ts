import {
  getProductBySlug,
  type CatalogProduct,
  type SellerOffer,
  type ProductVariant,
} from "../../products/data/products.data";
import type { CartItem } from "./customer-experience.types";

type CartRow = {
  item: CartItem;
  product: CatalogProduct;
  offer: SellerOffer;
  variant?: ProductVariant;
};
export type SellerCart = {
  sellerName: string;
  rows: CartRow[];
  subtotal: number;
  quantity: number;
  available: boolean;
};

// Each seller has a separate checkout. Keep both screens on the same calculation.
export function groupCartBySeller(items: CartItem[]) {
  const groups = new Map<string, SellerCart>();
  const unavailable: CartItem[] = [];
  for (const item of items) {
    const product = getProductBySlug(item.productSlug);
    const offer = product?.offers.find((candidate) => candidate.id === item.sellerOfferId);
    if (!product || !offer) {
      unavailable.push(item);
      continue;
    }
    const { sellerName } = offer;
    const group: SellerCart = groups.get(sellerName) ?? {
      sellerName,
      rows: [],
      subtotal: 0,
      quantity: 0,
      available: true,
    };
    const variant = product.variants?.find((option) => option.id === item.variantId);
    group.rows.push({ item, product, offer, variant });
    group.quantity += item.quantity;
    group.subtotal += item.unitPrice * item.quantity;
    group.available = group.available && offer.inStock;
    groups.set(sellerName, group);
  }
  return { sellerGroups: Array.from(groups.values()), unavailable };
}
export function selectSeller(groups: SellerCart[], seller?: string) {
  if (seller === undefined) return groups.length === 1 ? groups[0] : undefined;
  return groups.find((group) => group.sellerName === seller);
}
