import { sampleQuotations } from "./customer-experience.data";
export type RecordStatus =
  "submitted" | "needsInformation" | "draft" | "offersReceived" | "waitingForOffers";
export type QuotationRecord = {
  id: string;
  createdAt: string;
  property: string;
  status: RecordStatus;
  recipients: string[];
  offerCount: number;
  supplierLogo?: string;
  productImages?: string[];
  itemCount?: number;
  estimate?: number;
  draftStep?: number;
  location?: string;
  propertyType?: string;
  area?: string;
  projectType?: string;
  notes?: string;
  contactPerson?: string;
  phone?: string;
  roomRequirements?: { name: string; description: string }[];
  timeline?: { title: string; time: string; description: string }[];
};
export const normalQuotationRecords: QuotationRecord[] = sampleQuotations;
const root = "/images/home/reference/";
export const referenceQuotationRecords: QuotationRecord[] = [
  {
    id: "SQ1024",
    createdAt: "2026-01-26T10:24:00",
    property: "Apartment · New Cairo",
    status: "submitted",
    recipients: ["Hazer"],
    offerCount: 0,
    supplierLogo: root + "hazer.webp",
    productImages: [root + "switch.webp", root + "bulb.webp", root + "camera.webp"],
    itemCount: 6,
    estimate: 14760,
    location: "New Cairo, Cairo",
    propertyType: "Apartment",
    area: "140 m²",
    projectType: "Smart Home Setup",
    notes: "Prefer Hazer devices, with a turnkey installation and 1-year warranty.",
    contactPerson: "Hazer Sales Team",
    phone: "+20 100 234 5678",
    roomRequirements: [
      {
        name: "Living Room",
        description: "Smart lighting (dimmable), TV control (IR), and AC control.",
      },
      { name: "Master Bedroom", description: "Smart lighting, AC control, and smart curtains." },
      { name: "Bedroom 2", description: "Smart lighting and AC control." },
      { name: "Kitchen", description: "Smart lighting and a gas leak sensor (with alerts)." },
      { name: "Bathrooms (2)", description: "Smart lighting and motion-based exhaust control." },
      {
        name: "General",
        description:
          "Central control via a mobile app, scene automation (e.g., Night, Away), and basic security (door sensor at main door).",
      },
    ],
    timeline: [
      {
        title: "Quotation Saved",
        time: "Jan 26, 2026 at 11:24 AM",
        description: "Your quotation (SQ1024) has been saved and sent to Hazer for review.",
      },
      {
        title: "WhatsApp Opened",
        time: "Jan 26, 2026 at 11:28 AM",
        description: "You opened the WhatsApp chat with Hazer from this quotation.",
      },
    ],
  },
  {
    id: "SQ1023",
    createdAt: "2026-01-25T16:18:00",
    property: "",
    status: "needsInformation",
    recipients: ["Aster"],
    offerCount: 0,
    supplierLogo: root + "aster.webp",
    productImages: [
      "/images/products/smart-motion-sensor.svg",
      "/images/products/smart-curtain-motor.svg",
      root + "hubs.webp",
    ],
    itemCount: 4,
    estimate: 8590,
  },
  {
    id: "SQ1022",
    createdAt: "2026-01-25",
    property: "",
    status: "draft",
    recipients: [],
    offerCount: 0,
    draftStep: 3,
  },
];
export function quotationDate(value: string, locale: string) {
  const iso = /^\d{4}-\d{2}-\d{2}$/.test(value)
    ? value + "T00:00:00Z"
    : /(?:Z|[+-]\d{2}:?\d{2})$/i.test(value)
      ? value
      : value + "Z";
  const date = new Date(iso);
  if (!Number.isFinite(date.getTime())) return "—";
  return new Intl.DateTimeFormat(locale === "ar" ? "ar-EG" : "en-US", {
    year: "numeric",
    month: "short",
    day: "numeric",
    ...(value.includes("T") ? { hour: "numeric", minute: "2-digit" } : {}),
    timeZone: "UTC",
  }).format(date);
}
