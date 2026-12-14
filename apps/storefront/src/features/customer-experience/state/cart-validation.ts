import { getProductBySlug } from "../../products/data/products.data";
import type { CartItem } from "./customer-experience.types";

// Browser preview validation only. The server must independently authorize,
// price and reserve all order lines when a real checkout API exists.
export const MAX_CART_LINES = 100;
export const MAX_CART_QUANTITY = 10;
const MAX_STORAGE_CHARS = 512_000;

export function isRecord(value: unknown): value is Record<string, unknown> {
  return typeof value === "object" && value !== null && !Array.isArray(value);
}

export function cartQuantity(value: unknown): number | undefined {
  if (typeof value !== "number" || !Number.isFinite(value)) return undefined;
  return Math.max(1, Math.min(MAX_CART_QUANTITY, Math.floor(value)));
}

export function normalizeCartItem(value: unknown): CartItem | null {
  if (
    !isRecord(value) ||
    typeof value.productSlug !== "string" ||
    typeof value.sellerOfferId !== "string"
  )
    return null;
  const product = getProductBySlug(value.productSlug);
  const offer = product?.offers.find((candidate) => candidate.id === value.sellerOfferId);
  const quantity = cartQuantity(value.quantity);
  if (!product || !offer || quantity === undefined) return null;
  const variant = product.variants?.find((candidate) => candidate.id === value.variantId);
  if (value.variantId !== undefined && !variant) return null;
  const color = product.colors?.find((candidate) => candidate === value.color);
  if (value.color !== undefined && !color) return null;
  const unitPrice = variant?.price ?? offer.price;
  if (!Number.isFinite(unitPrice) || unitPrice < 0) return null;
  const id = [product.slug, offer.id, variant?.id ?? "default", color ?? "default"].join("::");
  return {
    id,
    productSlug: product.slug,
    sellerOfferId: offer.id,
    quantity,
    unitPrice,
    ...(variant ? { variantId: variant.id } : {}),
    ...(color ? { color } : {}),
  };
}

export function mergeCartLine(items: CartItem[], item: CartItem): CartItem[] {
  const existing = items.find((line) => line.id === item.id);
  if (existing)
    return items.map((line) =>
      line.id === item.id
        ? { ...item, quantity: Math.min(MAX_CART_QUANTITY, line.quantity + item.quantity) }
        : line,
    );
  return items.length < MAX_CART_LINES ? [...items, item] : items;
}

export function knownProductSlugs(value: unknown): string[] {
  if (!Array.isArray(value)) return [];
  return [
    ...new Set(
      value
        .slice(0, MAX_CART_LINES)
        .filter((slug): slug is string => typeof slug === "string" && !!getProductBySlug(slug)),
    ),
  ];
}

export function decodeCartStorage(raw: string | null) {
  const empty = {
    cartItems: [] as CartItem[],
    wishlistSlugs: [] as string[],
    quotationProductSlugs: [] as string[],
  };
  if (!raw || raw.length > MAX_STORAGE_CHARS) return empty;
  try {
    const parsed: unknown = JSON.parse(raw);
    if (!isRecord(parsed)) return empty;
    let cartItems: CartItem[] = [];
    if (Array.isArray(parsed.cartItems)) {
      for (const candidate of parsed.cartItems.slice(0, MAX_CART_LINES)) {
        const item = normalizeCartItem(candidate);
        if (item) cartItems = mergeCartLine(cartItems, item);
      }
    }
    return {
      cartItems,
      wishlistSlugs: knownProductSlugs(parsed.wishlistSlugs),
      quotationProductSlugs: knownProductSlugs(parsed.quotationProductSlugs),
    };
  } catch {
    return empty;
  }
}
