export type CustomerLocale = "en" | "ar";

export type CustomerProfile = {
  fullName: string;
  email: string;
  phone: string;
  governorate: string;
  city: string;
  preferredLanguage: CustomerLocale | null;
};

export type NotificationPreferences = {
  orderUpdates: boolean;
  quotationUpdates: boolean;
  supportUpdates: boolean;
  productNews: boolean;
};

export type AuthPreviewDraft = {
  email: string;
  fullName: string;
  customerType: "individual" | "business";
  flow: "verification" | "passwordReset";
} | null;

export type SupportTicketStatus = "open" | "inReview" | "resolved";

export type SupportTicketMessage = {
  id: string;
  author: "customer";
  body: string;
  createdAt: string;
  attachmentNames: string[];
};

export type SupportTicket = {
  id: string;
  subject: string;
  category: string;
  priority: "normal" | "high";
  status: SupportTicketStatus;
  createdAt: string;
  messages: SupportTicketMessage[];
};

export type CreateSupportTicketInput = {
  subject: string;
  category: string;
  priority: "normal" | "high";
  message: string;
  attachmentNames: string[];
};

export type ReturnPreviewStatus = "prepared";

export type ReturnRequestPreview = {
  id: string;
  orderId: string;
  productSlug: string;
  quantity: number;
  reason: string;
  details: string;
  evidenceNames: string[];
  createdAt: string;
  status: ReturnPreviewStatus;
};

export type CreateReturnPreviewInput = Omit<
  ReturnRequestPreview,
  "id" | "createdAt" | "status"
>;

export type CustomerServicesState = {
  profile: CustomerProfile;
  notificationPreferences: NotificationPreferences;
  authDraft: AuthPreviewDraft;
  tickets: SupportTicket[];
  returnRequests: ReturnRequestPreview[];
};

export type CustomerServicesContextValue = CustomerServicesState & {
  isHydrated: boolean;
  updateProfile: (patch: Partial<CustomerProfile>) => void;
  updateNotificationPreferences: (patch: Partial<NotificationPreferences>) => void;
  setAuthDraft: (draft: AuthPreviewDraft) => void;
  createTicket: (input: CreateSupportTicketInput) => string;
  replyToTicket: (ticketId: string, body: string, attachmentNames?: string[]) => void;
  createReturnPreview: (input: CreateReturnPreviewInput) => string;
  clearPreviewData: () => void;
};
