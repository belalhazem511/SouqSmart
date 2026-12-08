export type CompanyLocale = "en" | "ar";

export const companySections = [
  "overview",
  "requests",
  "offers",
  "orders",
  "installation",
  "products",
  "support",
  "profile",
  "shipments",
  "returns",
] as const;

export type CompanySection = (typeof companySections)[number];
export type CompanyResourceSection = Exclude<CompanySection, "overview">;
export type CompanyStatus =
  | "pending"
  | "submitted"
  | "draft"
  | "quoted"
  | "progress"
  | "processing"
  | "shipped"
  | "delivered"
  | "scheduled"
  | "completed"
  | "active"
  | "paused"
  | "lowStock"
  | "open"
  | "resolved"
  | "revision";

export interface CompanyRecord {
  id: string;
  title: string;
  subtitle: string;
  customer: string;
  date: string;
  status: CompanyStatus;
  value?: string;
  notes?: string[];
}
