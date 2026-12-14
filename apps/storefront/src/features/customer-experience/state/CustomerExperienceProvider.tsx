"use client";

import { createContext, useCallback, useContext, useMemo, type ReactNode } from "react";
import type { CartItemInput, CustomerExperienceContextValue } from "./customer-experience.types";

import { cartQuantity, mergeCartLine, normalizeCartItem } from "./cart-validation";
import { getProductBySlug } from "../../products/data/products.data";

import { useCustomerStorage, updateCustomerState } from "./customer-storage";
const CustomerExperienceContext = createContext<CustomerExperienceContextValue | null>(null);

export function CustomerExperienceProvider({ children }: { children: ReactNode }) {
  const { cartItems, wishlistSlugs, quotationProductSlugs, isHydrated } = useCustomerStorage();
  const addCartItem = useCallback((input: CartItemInput) => {
    const normalized = normalizeCartItem(input);
    if (!normalized) return;
    const offer = getProductBySlug(normalized.productSlug)?.offers.find(
      (item) => item.id === normalized.sellerOfferId,
    );
    if (!offer?.inStock) return;
    updateCustomerState((current) => {
      const cartItems = mergeCartLine(current.cartItems, normalized);
      return cartItems === current.cartItems ? current : { ...current, cartItems };
    });
  }, []);

  const updateCartQuantity = useCallback((itemId: string, quantity: number) => {
    const nextQuantity = cartQuantity(quantity);
    if (nextQuantity === undefined) return;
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
    if (!getProductBySlug(productSlug)) return;
    updateCustomerState((current) => ({
      ...current,
      wishlistSlugs: current.wishlistSlugs.includes(productSlug)
        ? current.wishlistSlugs.filter((slug) => slug !== productSlug)
        : [...current.wishlistSlugs, productSlug],
    }));
  }, []);

  const addQuotationProduct = useCallback((productSlug: string) => {
    if (!getProductBySlug(productSlug)) return;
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

  const value = useMemo<CustomerExperienceContextValue>(
    () => ({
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
    }),
    [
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
    ],
  );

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
