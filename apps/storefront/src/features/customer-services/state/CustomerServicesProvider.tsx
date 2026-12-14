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
  NotificationPreferences,
  ReturnRequestPreview,
  SupportTicket,
  SupportTicketMessage,
} from "./customer-services.types";

import {
  emptyState,
  subscribeToState,
  getStateSnapshot,
  getServerStateSnapshot,
  subscribeToHydration,
  getHydrationSnapshot,
  getServerHydrationSnapshot,
  markClientHydrated,
  updateState,
  createLocalId,
} from "./customerStorage";
const CustomerServicesContext = createContext<CustomerServicesContextValue | null>(null);

export function CustomerServicesProvider({ children }: { children: ReactNode }) {
  const state = useSyncExternalStore(subscribeToState, getStateSnapshot, getServerStateSnapshot);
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

  const updateNotificationPreferences = useCallback((patch: Partial<NotificationPreferences>) => {
    updateState((current) => ({
      ...current,
      notificationPreferences: {
        ...current.notificationPreferences,
        ...patch,
      },
    }));
  }, []);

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
      tickets: [ticket, ...current.tickets].slice(0, 100),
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
          ticket.id === ticketId && ticket.status !== "resolved" && ticket.messages.length < 100
            ? { ...ticket, messages: [...ticket.messages, message] }
            : ticket,
        ),
      }));
    },
    [],
  );

  const createReturnPreview = useCallback((input: CreateReturnPreviewInput) => {
    const requestId = createLocalId("SS-RET");
    const request: ReturnRequestPreview = {
      ...input,
      id: requestId,
      createdAt: new Date().toISOString(),
      status: "prepared",
    };
    updateState((current) => ({
      ...current,
      returnRequests: [request, ...current.returnRequests].slice(0, 100),
    }));

    return requestId;
  }, []);

  const clearPreviewData = useCallback(() => {
    updateState(() => ({
      ...emptyState,
      authDraft: null,
    }));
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
    <CustomerServicesContext.Provider value={value}>{children}</CustomerServicesContext.Provider>
  );
}

export function useCustomerServices(): CustomerServicesContextValue {
  const context = useContext(CustomerServicesContext);

  if (!context) {
    throw new Error("useCustomerServices must be used inside CustomerServicesProvider.");
  }

  return context;
}
