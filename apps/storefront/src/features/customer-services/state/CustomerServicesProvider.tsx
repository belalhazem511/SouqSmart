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
  AuthPreviewDraft,
  CreateReturnPreviewInput,
  CreateSupportTicketInput,
  CustomerProfile,
  CustomerServicesContextValue,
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

const emptyState: CustomerServicesState = {
  profile: emptyProfile,
  notificationPreferences: defaultPreferences,
  authDraft: null,
  tickets: [],
  returnRequests: [],
};

const CustomerServicesContext = createContext<CustomerServicesContextValue | null>(null);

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
    (value.status === "open" ||
      value.status === "inReview" ||
      value.status === "resolved") &&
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

function createLocalId(prefix: string): string {
  const suffix =
    typeof crypto !== "undefined" && "randomUUID" in crypto
      ? crypto.randomUUID().slice(0, 8).toUpperCase()
      : Date.now().toString(36).toUpperCase();

  return `${prefix}-${suffix}`;
}

function readStoredState(): CustomerServicesState {
  try {
    const raw = window.localStorage.getItem(STORAGE_KEY);
    if (!raw) return emptyState;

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
        ? parsed.tickets.filter(isSupportTicket)
        : [],
      returnRequests: Array.isArray(parsed.returnRequests)
        ? parsed.returnRequests.filter(isReturnRequestPreview)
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

function getStateSnapshot() {
  return customerServicesState;
}

function getServerStateSnapshot() {
  return emptyState;
}

function getHydrationSnapshot() {
  return isClientHydrated;
}

function getServerHydrationSnapshot() {
  return false;
}

function handleStorageChange(event: StorageEvent) {
  if (event.storageArea !== window.localStorage) return;
  if (event.key !== null && event.key !== STORAGE_KEY) return;

  customerServicesState = readStoredState();
  notify(stateListeners);
}

function subscribeToState(listener: () => void) {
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

function subscribeToHydration(listener: () => void) {
  hydrationListeners.add(listener);
  return () => hydrationListeners.delete(listener);
}

function markClientHydrated() {
  if (isClientHydrated) return;
  isClientHydrated = true;
  notify(hydrationListeners);
}

function updateState(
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

export function CustomerServicesProvider({ children }: { children: ReactNode }) {
  const state = useSyncExternalStore(
    subscribeToState,
    getStateSnapshot,
    getServerStateSnapshot,
  );
  const isHydrated = useSyncExternalStore(
    subscribeToHydration,
    getHydrationSnapshot,
    getServerHydrationSnapshot,
  );

  useEffect(() => {
    markClientHydrated();
  }, []);

  const updateProfile = useCallback((patch: Partial<CustomerProfile>) => {
    updateState((current) => ({
      ...current,
      profile: { ...current.profile, ...patch },
    }));
  }, []);

  const updateNotificationPreferences = useCallback(
    (patch: Partial<NotificationPreferences>) => {
      updateState((current) => ({
        ...current,
        notificationPreferences: {
          ...current.notificationPreferences,
          ...patch,
        },
      }));
    },
    [],
  );

  const setAuthDraft = useCallback((draft: AuthPreviewDraft) => {
    updateState((current) => ({ ...current, authDraft: draft }), false);
  }, []);

  const createTicket = useCallback((input: CreateSupportTicketInput) => {
    const createdAt = new Date().toISOString();
    const ticketId = createLocalId("SS-TKT");
    const firstMessage: SupportTicketMessage = {
      id: createLocalId("MSG"),
      author: "customer",
      body: input.message.trim(),
      createdAt,
      attachmentNames: input.attachmentNames,
    };

    const ticket: SupportTicket = {
      id: ticketId,
      subject: input.subject.trim(),
      category: input.category,
      priority: input.priority,
      status: "open",
      createdAt,
      messages: [firstMessage],
    };

    updateState((current) => ({
      ...current,
      tickets: [ticket, ...current.tickets],
    }));

    return ticketId;
  }, []);

  const replyToTicket = useCallback(
    (ticketId: string, body: string, attachmentNames: string[] = []) => {
      const message: SupportTicketMessage = {
        id: createLocalId("MSG"),
        author: "customer",
        body: body.trim(),
        createdAt: new Date().toISOString(),
        attachmentNames,
      };

      updateState((current) => ({
        ...current,
        tickets: current.tickets.map((ticket) =>
          ticket.id === ticketId
            ? { ...ticket, messages: [...ticket.messages, message] }
            : ticket,
        ),
      }));
    },
    [],
  );

  const createReturnPreview = useCallback((input: CreateReturnPreviewInput) => {
    const requestId = createLocalId("SS-RET");
    updateState((current) => ({
      ...current,
      returnRequests: [
        {
          ...input,
          id: requestId,
          createdAt: new Date().toISOString(),
          status: "prepared",
        },
        ...current.returnRequests,
      ],
    }));

    return requestId;
  }, []);

  const clearPreviewData = useCallback(() => {
    updateState(
      () => ({
        ...emptyState,
        authDraft: null,
      }),
    );
  }, []);

  const value = useMemo<CustomerServicesContextValue>(
    () => ({
      ...state,
      isHydrated,
      updateProfile,
      updateNotificationPreferences,
      setAuthDraft,
      createTicket,
      replyToTicket,
      createReturnPreview,
      clearPreviewData,
    }),
    [
      state,
      isHydrated,
      updateProfile,
      updateNotificationPreferences,
      setAuthDraft,
      createTicket,
      replyToTicket,
      createReturnPreview,
      clearPreviewData,
    ],
  );

  return (
    <CustomerServicesContext.Provider value={value}>
      {children}
    </CustomerServicesContext.Provider>
  );
}

export function useCustomerServices(): CustomerServicesContextValue {
  const context = useContext(CustomerServicesContext);

  if (!context) {
    throw new Error("useCustomerServices must be used inside CustomerServicesProvider.");
  }

  return context;
}
