export type AdminLocale = "en" | "ar";

export const adminSections = [
  "overview",
  "products",
  "companies",
  "quotations",
  "orders",
  "payments",
  "access",
  "support",
  "settings",
  "shipments",
  "returns",
  "refunds",
] as const;

export type AdminSection = (typeof adminSections)[number];
export type AdminResourceSection = Exclude<AdminSection, "overview">;
export type AdminStatus =
  | "pending"
  | "approved"
  | "revision"
  | "active"
  | "paused"
  | "submitted"
  | "progress"
  | "quoted"
  | "processing"
  | "shipped"
  | "delivered"
  | "failed"
  | "settled"
  | "reconciliation"
  | "open"
  | "resolved"
  | "draft"
  | "disabled";

export interface AdminRecord {
  id: string;
  title: string;
  subtitle: string;
  owner: string;
  date: string;
  status: AdminStatus;
  value?: string;
  notes?: string[];
  reference?: string;
}

