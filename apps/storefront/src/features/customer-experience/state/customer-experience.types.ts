export type CartItemInput = {
  productSlug: string;
  sellerOfferId: string;
  quantity: number;
  unitPrice: number;
  variantId?: string;
  color?: string;
};

export type CartItem = CartItemInput & {
  id: string;
};

export type CustomerExperienceContextValue = {
  cartItems: CartItem[];
  cartCount: number;
  cartSubtotal: number;
  wishlistSlugs: string[];
  quotationProductSlugs: string[];
  isHydrated: boolean;
  addCartItem: (item: CartItemInput) => void;
  updateCartQuantity: (itemId: string, quantity: number) => void;
  removeCartItem: (itemId: string) => void;
  clearCart: () => void;
  toggleWishlist: (productSlug: string) => void;
  addQuotationProduct: (productSlug: string) => void;
  removeQuotationProduct: (productSlug: string) => void;
  clearQuotationProducts: () => void;
};
