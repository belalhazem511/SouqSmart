export type PreviewOrderStatus = "processing" | "inTransit" | "delivered";

export type PreviewOrderItem = {
  productSlug: string;
  sellerName: string;
  quantity: number;
  unitPrice: number;
};

export type PreviewVendorOrder = {
  sellerName: string;
  status: "processing" | "shipped" | "delivered";
  items: PreviewOrderItem[];
};

export type PreviewOrder = {
  id: string;
  placedAt: string;
  status: PreviewOrderStatus;
  vendorOrders: PreviewVendorOrder[];
  total: number;
};

export const sampleOrders: PreviewOrder[] = [
  {
    id: "SS-10248",
    placedAt: "2026-12-03",
    status: "inTransit",
    total: 3449,
    vendorOrders: [
      {
        sellerName: "Aura",
        status: "shipped",
        items: [
          {
            productSlug: "avatto-3-gang-smart-switch",
            sellerName: "Aura",
            quantity: 1,
            unitPrice: 1450,
          },
        ],
      },
      {
        sellerName: "Aqara",
        status: "processing",
        items: [
          { productSlug: "indoor-camera-2k", sellerName: "Aqara", quantity: 1, unitPrice: 1999 },
        ],
      },
    ],
  },
  {
    id: "SS-10219",
    placedAt: "2026-11-25",
    status: "delivered",
    total: 5649,
    vendorOrders: [
      {
        sellerName: "AVATTO Egypt",
        status: "delivered",
        items: [
          {
            productSlug: "rgb-smart-bulb-10w",
            sellerName: "AVATTO Egypt",
            quantity: 1,
            unitPrice: 399,
          },
        ],
      },
      {
        sellerName: "SONOFF",
        status: "delivered",
        items: [
          { productSlug: "smart-door-lock", sellerName: "SONOFF", quantity: 1, unitPrice: 5250 },
        ],
      },
    ],
  },
];

export function getSampleOrderById(id: string): PreviewOrder | undefined {
  return sampleOrders.find((order) => order.id.toLowerCase() === id.toLowerCase());
}

export const sampleQuotations = [
  {
    id: "SQ-2048",
    createdAt: "2026-12-02",
    property: "Apartment · New Cairo",
    status: "offersReceived" as const,
    recipients: ["Aura", "AVATTO Egypt"],
    offerCount: 2,
  },
  {
    id: "SQ-2016",
    createdAt: "2026-11-28",
    property: "Villa · Sheikh Zayed",
    status: "waitingForOffers" as const,
    recipients: ["SONOFF"],
    offerCount: 0,
  },
  {
    id: "SQ-1992",
    createdAt: "2026-11-20",
    property: "Office · Cairo",
    status: "draft" as const,
    recipients: [],
    offerCount: 0,
  },
];

export const sampleNotifications = [
  {
    id: "notice-1",
    titleKey: "orderUpdate",
    descriptionKey: "orderUpdateDescription",
    date: "2026-12-03",
    unread: true,
  },
  {
    id: "notice-2",
    titleKey: "quotationOffers",
    descriptionKey: "quotationOffersDescription",
    date: "2026-12-02",
    unread: true,
  },
  {
    id: "notice-3",
    titleKey: "wishlistPrice",
    descriptionKey: "wishlistPriceDescription",
    date: "2026-11-30",
    unread: false,
  },
  {
    id: "notice-4",
    titleKey: "accountSecurity",
    descriptionKey: "accountSecurityDescription",
    date: "2026-11-28",
    unread: false,
  },
];
