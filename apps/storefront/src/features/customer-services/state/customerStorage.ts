"use client";

import type {
  CustomerProfile,
  CustomerServicesState,
  NotificationPreferences,
  ReturnRequestPreview,
  SupportTicket,
  SupportTicketMessage,
} from "./customer-services.types";

const STORAGE_KEY = "souq-smart:customer-services-preview:v1";

const emptyProfile: CustomerProfile = {
  fullName: "",
  email: "",
  phone: "",
  governorate: "Cairo",
  city: "",
  preferredLanguage: null,
};

const defaultPreferences: NotificationPreferences = {
  orderUpdates: true,
  quotationUpdates: true,
  supportUpdates: true,
  productNews: false,
};

export const emptyState: CustomerServicesState = {
  profile: emptyProfile,
  notificationPreferences: defaultPreferences,
  authDraft: null,
  tickets: [],
  returnRequests: [],
};

function isRecord(value: unknown): value is Record<string, unknown> {
  return typeof value === "object" && value !== null;
}

function isSupportTicketMessage(value: unknown): value is SupportTicketMessage {
  return (
    isRecord(value) &&
    typeof value.id === "string" &&
    value.author === "customer" &&
    typeof value.body === "string" &&
    typeof value.createdAt === "string" &&
    Array.isArray(value.attachmentNames) &&
    value.attachmentNames.every((name) => typeof name === "string")
  );
}

function isSupportTicket(value: unknown): value is SupportTicket {
  return (
    isRecord(value) &&
    typeof value.id === "string" &&
    typeof value.subject === "string" &&
    typeof value.category === "string" &&
    (value.priority === "normal" || value.priority === "high") &&
    (value.status === "open" || value.status === "inReview" || value.status === "resolved") &&
    typeof value.createdAt === "string" &&
    Array.isArray(value.messages) &&
    value.messages.every(isSupportTicketMessage)
  );
}

function isReturnRequestPreview(value: unknown): value is ReturnRequestPreview {
  return (
    isRecord(value) &&
    typeof value.id === "string" &&
    typeof value.orderId === "string" &&
    typeof value.productSlug === "string" &&
    typeof value.quantity === "number" &&
    Number.isInteger(value.quantity) &&
    value.quantity >= 1 &&
    typeof value.reason === "string" &&
    typeof value.details === "string" &&
    Array.isArray(value.evidenceNames) &&
    value.evidenceNames.every((name) => typeof name === "string") &&
    typeof value.createdAt === "string" &&
    value.status === "prepared"
  );
}

export function createLocalId(prefix: string): string {
  const suffix =
    typeof crypto !== "undefined" && "randomUUID" in crypto
      ? crypto.randomUUID().toUpperCase()
      : Date.now().toString(36).toUpperCase();

  return `${prefix}-${suffix}`;
}

function readStoredState(): CustomerServicesState {
  try {
    const raw = window.localStorage.getItem(STORAGE_KEY);
    if (!raw || raw.length > 1_000_000) return emptyState;

    const parsed: unknown = JSON.parse(raw);
    if (!isRecord(parsed)) return emptyState;

    const profile = isRecord(parsed.profile) ? parsed.profile : {};
    const preferences = isRecord(parsed.notificationPreferences)
      ? parsed.notificationPreferences
      : {};

    return {
      profile: {
        fullName: typeof profile.fullName === "string" ? profile.fullName : "",
        email: typeof profile.email === "string" ? profile.email : "",
        phone: typeof profile.phone === "string" ? profile.phone : "",
        governorate: typeof profile.governorate === "string" ? profile.governorate : "Cairo",
        city: typeof profile.city === "string" ? profile.city : "",
        preferredLanguage:
          profile.preferredLanguage === "en" || profile.preferredLanguage === "ar"
            ? profile.preferredLanguage
            : null,
      },
      notificationPreferences: {
        orderUpdates:
          typeof preferences.orderUpdates === "boolean"
            ? preferences.orderUpdates
            : defaultPreferences.orderUpdates,
        quotationUpdates:
          typeof preferences.quotationUpdates === "boolean"
            ? preferences.quotationUpdates
            : defaultPreferences.quotationUpdates,
        supportUpdates:
          typeof preferences.supportUpdates === "boolean"
            ? preferences.supportUpdates
            : defaultPreferences.supportUpdates,
        productNews:
          typeof preferences.productNews === "boolean"
            ? preferences.productNews
            : defaultPreferences.productNews,
      },
      authDraft: null,
      tickets: Array.isArray(parsed.tickets)
        ? parsed.tickets.slice(0, 100).filter(isSupportTicket)
        : [],
      returnRequests: Array.isArray(parsed.returnRequests)
        ? parsed.returnRequests.slice(0, 100).filter(isReturnRequestPreview)
        : [],
    };
  } catch {
    return emptyState;
  }
}

function persistState(state: CustomerServicesState) {
  try {
    // Auth drafts are intentionally memory-only. Passwords and verification codes
    // are never written to localStorage.
    const persistedState = {
      profile: state.profile,
      notificationPreferences: state.notificationPreferences,
      tickets: state.tickets,
      returnRequests: state.returnRequests,
    };
    window.localStorage.setItem(STORAGE_KEY, JSON.stringify(persistedState));
  } catch {
    // The preview remains usable for the current tab if storage is unavailable.
  }
}

let customerServicesState: CustomerServicesState =
  typeof window === "undefined" ? emptyState : readStoredState();
let isClientHydrated = false;
const stateListeners = new Set<() => void>();
const hydrationListeners = new Set<() => void>();
let storageListenerAttached = false;

function notify(listeners: Set<() => void>) {
  listeners.forEach((listener) => listener());
}

export function getStateSnapshot() {
  return customerServicesState;
}

export function getServerStateSnapshot() {
  return emptyState;
}

export function getHydrationSnapshot() {
  return isClientHydrated;
}

export function getServerHydrationSnapshot() {
  return false;
}

function handleStorageChange(event: StorageEvent) {
  if (event.storageArea !== window.localStorage) return;
  if (event.key !== null && event.key !== STORAGE_KEY) return;

  customerServicesState = readStoredState();
  notify(stateListeners);
}

export function subscribeToState(listener: () => void) {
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

export function subscribeToHydration(listener: () => void) {
  hydrationListeners.add(listener);
  return () => hydrationListeners.delete(listener);
}

export function markClientHydrated() {
  if (isClientHydrated) return;
  isClientHydrated = true;
  notify(hydrationListeners);
}

export function updateState(
  updater: (current: CustomerServicesState) => CustomerServicesState,
  shouldPersist = true,
) {
  const nextState = updater(customerServicesState);
  if (nextState === customerServicesState) return;

  customerServicesState = nextState;

  if (shouldPersist && typeof window !== "undefined") {
    persistState(customerServicesState);
  }

  notify(stateListeners);
}
