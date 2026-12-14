import { useSyncExternalStore } from "react";
import { decodeCartStorage } from "./cart-validation";
import type { CartItem } from "./customer-experience.types";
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

function readStoredState(): StoredCustomerState {
  try {
    return decodeCartStorage(window.localStorage.getItem(STORAGE_KEY));
  } catch {
    return emptyStoredState;
  }
}

const stateListeners = new Set<() => void>();

// The server always starts from an empty snapshot. The browser reads its saved
// guest state once when this client module is initialized, then React adopts it
// after hydration through useSyncExternalStore.
let customerState: StoredCustomerState =
  typeof window === "undefined" ? emptyStoredState : readStoredState();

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

  if (stateListeners.size === 1) {
    window.addEventListener("storage", handleStorageChange);
  }

  return () => {
    stateListeners.delete(listener);

    if (stateListeners.size === 0) {
      window.removeEventListener("storage", handleStorageChange);
    }
  };
}

export function updateCustomerState(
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

// Server rendering starts empty and React switches to browser data after hydration.
const subscribeOnce = () => () => {};
export function useCustomerStorage() {
  const state = useSyncExternalStore(
    subscribeToCustomerState,
    getCustomerStateSnapshot,
    getServerCustomerStateSnapshot,
  );
  const isHydrated = useSyncExternalStore(
    subscribeOnce,
    () => true,
    () => false,
  );
  return { ...state, isHydrated };
}
