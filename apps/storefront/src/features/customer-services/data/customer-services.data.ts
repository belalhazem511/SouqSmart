export type HelpCategoryId = "shopping" | "quotations" | "payments" | "account";

export const helpCategories: { id: HelpCategoryId; faqIds: string[] }[] = [
  { id: "shopping", faqIds: ["placingOrder", "trackingOrder", "multipleSellers"] },
  { id: "quotations", faqIds: ["createQuotation"] },
  { id: "payments", faqIds: ["paymentMethods", "refundReview"] },
  { id: "account", faqIds: ["verifyEmail", "contactSupport"] },
];

export const helpFaqs = [
  { id: "placingOrder", category: "shopping" },
  { id: "trackingOrder", category: "shopping" },
  { id: "multipleSellers", category: "shopping" },
  { id: "createQuotation", category: "quotations" },
  { id: "paymentMethods", category: "payments" },
  { id: "refundReview", category: "payments" },
  { id: "verifyEmail", category: "account" },
  { id: "contactSupport", category: "account" },
] as const;

export type ShipmentEventKey =
  | "orderConfirmed"
  | "preparing"
  | "pickedUp"
  | "inTransit"
  | "outForDelivery"
  | "delivered";

export type ShipmentPreview = {
  id: string;
  sellerName: string;
  trackingCode: string;
  carrier: "sampleCarrier";
  status: "processing" | "inTransit" | "delivered";
  events: {
    key: ShipmentEventKey;
    date: string;
    location: "seller" | "cairoHub" | "regionalHub" | "destination";
  }[];
};

const sampleShipments: Record<string, ShipmentPreview[]> = {
  "SS-10248": [
    {
      id: "SHIP-10248-HZ",
      sellerName: "Aura",
      trackingCode: "PREVIEW-HZ-10248",
      carrier: "sampleCarrier",
      status: "inTransit",
      events: [
        { key: "orderConfirmed", date: "2026-12-03T10:20:00+02:00", location: "seller" },
        { key: "preparing", date: "2026-12-04T13:10:00+02:00", location: "seller" },
        { key: "pickedUp", date: "2026-12-05T09:30:00+02:00", location: "cairoHub" },
        { key: "inTransit", date: "2026-12-06T16:00:00+02:00", location: "regionalHub" },
      ],
    },
    {
      id: "SHIP-10248-DL",
      sellerName: "Aqara",
      trackingCode: "PREVIEW-DL-10248",
      carrier: "sampleCarrier",
      status: "processing",
      events: [
        { key: "orderConfirmed", date: "2026-12-03T10:20:00+02:00", location: "seller" },
        { key: "preparing", date: "2026-12-04T15:00:00+02:00", location: "seller" },
      ],
    },
  ],
  "SS-10219": [
    {
      id: "SHIP-10219-AS",
      sellerName: "AVATTO Egypt",
      trackingCode: "PREVIEW-AS-10219",
      carrier: "sampleCarrier",
      status: "delivered",
      events: [
        { key: "orderConfirmed", date: "2026-11-25T09:00:00+02:00", location: "seller" },
        { key: "preparing", date: "2026-11-26T12:00:00+02:00", location: "seller" },
        { key: "pickedUp", date: "2026-11-27T08:30:00+02:00", location: "cairoHub" },
        { key: "inTransit", date: "2026-11-28T11:15:00+02:00", location: "regionalHub" },
        { key: "outForDelivery", date: "2026-11-29T08:00:00+02:00", location: "destination" },
        { key: "delivered", date: "2026-11-29T14:25:00+02:00", location: "destination" },
      ],
    },
    {
      id: "SHIP-10219-HL",
      sellerName: "SONOFF",
      trackingCode: "PREVIEW-HL-10219",
      carrier: "sampleCarrier",
      status: "delivered",
      events: [
        { key: "orderConfirmed", date: "2026-11-25T09:00:00+02:00", location: "seller" },
        { key: "preparing", date: "2026-11-26T10:45:00+02:00", location: "seller" },
        { key: "pickedUp", date: "2026-11-27T09:00:00+02:00", location: "cairoHub" },
        { key: "inTransit", date: "2026-11-28T13:10:00+02:00", location: "regionalHub" },
        { key: "outForDelivery", date: "2026-11-29T08:10:00+02:00", location: "destination" },
        { key: "delivered", date: "2026-11-29T15:00:00+02:00", location: "destination" },
      ],
    },
  ],
};

export function getSampleShipments(orderId: string): ShipmentPreview[] {
  return sampleShipments[orderId] ?? [];
}
