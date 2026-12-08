"use client";

import {
  createContext,
  useCallback,
  useContext,
  useEffect,
  useMemo,
  useSyncExternalStore,
  type ReactNode,
} from "react";
import type {
  CartItem,
  CartItemInput,
  CustomerExperienceContextValue,
} from "./customer-experience.types";

const STORAGE_KEY = "souq-smart:customer-experience:v1";

type StoredCustomerState = {
  cartItems: CartItem[];
  wishlistSlugs: string[];
  quotationProductSlugs: string[];
};

const emptyStoredState: StoredCustomerState = {
  cartItems: [],
  wishlistSlugs: [],
  quotationProductSlugs: [],
};

const CustomerExperienceContext = createContext<CustomerExperienceContextValue | null>(null);

function isRecord(value: unknown): value is Record<string, unknown> {
  return typeof value === "object" && value !== null;
}

function isCartItem(value: unknown): value is CartItem {
  if (!isRecord(value)) return false;
  return (
    typeof value.id === "string" &&
    typeof value.productSlug === "string" &&
    typeof value.sellerOfferId === "string" &&
    typeof value.quantity === "number" &&
    Number.isInteger(value.quantity) &&
    value.quantity >= 1 &&
    value.quantity <= 10 &&
    typeof value.unitPrice === "number" &&
    Number.isFinite(value.unitPrice) &&
    value.unitPrice >= 0 &&
    (value.variantId === undefined || typeof value.variantId === "string") &&
    (value.color === undefined || typeof value.color === "string")
  );
}

function readStoredState(): StoredCustomerState {
  try {
    const raw = window.localStorage.getItem(STORAGE_KEY);
    if (!raw) return emptyStoredState;
    const parsed: unknown = JSON.parse(raw);
    if (!isRecord(parsed)) return emptyStoredState;

    return {
      cartItems: Array.isArray(parsed.cartItems) ? parsed.cartItems.filter(isCartItem) : [],
      wishlistSlugs: Array.isArray(parsed.wishlistSlugs)
        ? parsed.wishlistSlugs.filter((slug): slug is string => typeof slug === "string")
        : [],
      quotationProductSlugs: Array.isArray(parsed.quotationProductSlugs)
        ? parsed.quotationProductSlugs.filter((slug): slug is string => typeof slug === "string")
        : [],
    };
  } catch {
    return emptyStoredState;
  }
}

function createCartItemId(item: CartItemInput): string {
  return [item.productSlug, item.sellerOfferId, item.variantId ?? "default", item.color ?? "default"].join("::");
}

const stateListeners = new Set<() => void>();
const hydrationListeners = new Set<() => void>();

// The server always starts from an empty snapshot. The browser reads its saved
// guest state once when this client module is initialized, then React adopts it
// after hydration through useSyncExternalStore.
let customerState: StoredCustomerState =
  typeof window === "undefined" ? emptyStoredState : readStoredState();
let clientIsHydrated = false;
let storageListenerAttached = false;

function notify(listeners: Set<() => void>) {
  listeners.forEach((listener) => listener());
}

function getCustomerStateSnapshot(): StoredCustomerState {
  return customerState;
}

function getServerCustomerStateSnapshot(): StoredCustomerState {
  return emptyStoredState;
}

function handleStorageChange(event: StorageEvent) {
  if (event.storageArea !== window.localStorage) return;
  if (event.key !== null && event.key !== STORAGE_KEY) return;

  customerState = readStoredState();
  notify(stateListeners);
}

function subscribeToCustomerState(listener: () => void) {
  stateListeners.add(listener);

  if (typeof window !== "undefined" && !storageListenerAttached) {
    window.addEventListener("storage", handleStorageChange);
    storageListenerAttached = true;
  }

  return () => {
    stateListeners.delete(listener);

    if (stateListeners.size === 0 && storageListenerAttached && typeof window !== "undefined") {
      window.removeEventListener("storage", handleStorageChange);
      storageListenerAttached = false;
    }
  };
}

function getHydrationSnapshot(): boolean {
  return clientIsHydrated;
}

function getServerHydrationSnapshot(): boolean {
  return false;
}

function subscribeToHydration(listener: () => void) {
  hydrationListeners.add(listener);
  return () => hydrationListeners.delete(listener);
}

function markClientHydrated() {
  if (clientIsHydrated) return;
  clientIsHydrated = true;
  notify(hydrationListeners);
}

function updateCustomerState(
  updater: (current: StoredCustomerState) => StoredCustomerState,
) {
  const nextState = updater(customerState);
  if (nextState === customerState) return;

  customerState = nextState;

  try {
    if (typeof window !== "undefined") {
      window.localStorage.setItem(STORAGE_KEY, JSON.stringify(customerState));
    }
  } catch {
    // The UI remains usable for this session when browser storage is unavailable.
  }

  notify(stateListeners);
}

export function CustomerExperienceProvider({ children }: { children: ReactNode }) {
  const storedState = useSyncExternalStore(
    subscribeToCustomerState,
    getCustomerStateSnapshot,
    getServerCustomerStateSnapshot,
  );
  const isHydrated = useSyncExternalStore(
    subscribeToHydration,
    getHydrationSnapshot,
    getServerHydrationSnapshot,
  );

  useEffect(() => {
    markClientHydrated();
  }, []);

  const { cartItems, wishlistSlugs, quotationProductSlugs } = storedState;

  const addCartItem = useCallback((input: CartItemInput) => {
    const normalized: CartItem = {
      ...input,
      id: createCartItemId(input),
      quantity: Math.min(10, Math.max(1, Math.floor(input.quantity))),
    };

    updateCustomerState((current) => {
      const existing = current.cartItems.find((item) => item.id === normalized.id);
      const nextCartItems = !existing
        ? [...current.cartItems, normalized]
        : current.cartItems.map((item) =>
            item.id === normalized.id
              ? { ...item, quantity: Math.min(10, item.quantity + normalized.quantity) }
              : item,
          );

      return { ...current, cartItems: nextCartItems };
    });
  }, []);

  const updateCartQuantity = useCallback((itemId: string, quantity: number) => {
    const nextQuantity = Math.min(10, Math.max(1, Math.floor(quantity)));
    updateCustomerState((current) => ({
      ...current,
      cartItems: current.cartItems.map((item) =>
        item.id === itemId ? { ...item, quantity: nextQuantity } : item,
      ),
    }));
  }, []);

  const removeCartItem = useCallback((itemId: string) => {
    updateCustomerState((current) => ({
      ...current,
      cartItems: current.cartItems.filter((item) => item.id !== itemId),
    }));
  }, []);

  const clearCart = useCallback(() => {
    updateCustomerState((current) =>
      current.cartItems.length === 0 ? current : { ...current, cartItems: [] },
    );
  }, []);

  const toggleWishlist = useCallback((productSlug: string) => {
    updateCustomerState((current) => ({
      ...current,
      wishlistSlugs: current.wishlistSlugs.includes(productSlug)
        ? current.wishlistSlugs.filter((slug) => slug !== productSlug)
        : [...current.wishlistSlugs, productSlug],
    }));
  }, []);

  const addQuotationProduct = useCallback((productSlug: string) => {
    updateCustomerState((current) =>
      current.quotationProductSlugs.includes(productSlug)
        ? current
        : { ...current, quotationProductSlugs: [...current.quotationProductSlugs, productSlug] },
    );
  }, []);

  const removeQuotationProduct = useCallback((productSlug: string) => {
    updateCustomerState((current) => ({
      ...current,
      quotationProductSlugs: current.quotationProductSlugs.filter((slug) => slug !== productSlug),
    }));
  }, []);

  const clearQuotationProducts = useCallback(() => {
    updateCustomerState((current) =>
      current.quotationProductSlugs.length === 0
        ? current
        : { ...current, quotationProductSlugs: [] },
    );
  }, []);

  const value = useMemo<CustomerExperienceContextValue>(() => ({
    cartItems,
    cartCount: cartItems.reduce((total, item) => total + item.quantity, 0),
    cartSubtotal: cartItems.reduce((total, item) => total + item.unitPrice * item.quantity, 0),
    wishlistSlugs,
    quotationProductSlugs,
    isHydrated,
    addCartItem,
    updateCartQuantity,
    removeCartItem,
    clearCart,
    toggleWishlist,
    addQuotationProduct,
    removeQuotationProduct,
    clearQuotationProducts,
  }), [
    cartItems,
    wishlistSlugs,
    quotationProductSlugs,
    isHydrated,
    addCartItem,
    updateCartQuantity,
    removeCartItem,
    clearCart,
    toggleWishlist,
    addQuotationProduct,
    removeQuotationProduct,
    clearQuotationProducts,
  ]);

  return (
    <CustomerExperienceContext.Provider value={value}>
      {children}
    </CustomerExperienceContext.Provider>
  );
}

export function useCustomerExperience(): CustomerExperienceContextValue {
  const context = useContext(CustomerExperienceContext);
  if (!context) {
    throw new Error("useCustomerExperience must be used inside CustomerExperienceProvider.");
  }
  return context;
}
