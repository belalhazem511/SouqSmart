import { marketProducts, type MarketKey } from "./market.data";
export const productCategories = [
  "switches",
  "lighting",
  "curtains",
  "sensors",
  "security",
  "hubs",
  "sockets",
  "distribution",
  "cables",
  "networking",
  "intercom",
  "audio",
  "indoor",
  "outdoor",
] as const;

export type ProductCategory = (typeof productCategories)[number];
export type CatalogSort = "recommended" | "price-asc" | "price-desc" | "rating" | "newest";

export type ProductMessageKey =
  | MarketKey
  | "avattoSwitch"
  | "rgbBulb"
  | "indoorCamera"
  | "smartLock"
  | "motionSensor"
  | "curtainMotor"
  | "smartHub"
  | "videoDoorbell";

export type ProductBadge = "bestSeller" | "newArrival" | "officialBrand";
export type ProductVariantKey = "oneGang" | "twoGang" | "threeGang";
export type ProductColorKey = "black" | "white" | "silver";

export type ProductSpecKey =
  | "type"
  | "connectivity"
  | "control"
  | "voiceAssistants"
  | "power"
  | "maxLoad"
  | "material"
  | "dimensions"
  | "warranty"
  | "brightness"
  | "colorRange"
  | "compatibility"
  | "resolution"
  | "nightVision"
  | "storage"
  | "detection"
  | "accessMethods"
  | "users"
  | "battery"
  | "emergencyPower"
  | "detectionRange"
  | "detectionAngle"
  | "installation"
  | "hubRequirement"
  | "loadCapacity"
  | "noise"
  | "protocols"
  | "deviceCapacity"
  | "audio";

export type ProductSpec = {
  key: ProductSpecKey;
  value: string;
};

export type SellerOffer = {
  id: string;
  sellerName: string;
  sellerRating: number;
  price: number;
  inStock: boolean;
  trusted: boolean;
  deliveryDays: string;
};

export type ProductVariant = {
  id: string;
  labelKey: ProductVariantKey;
  model: string;
  price: number;
};

export type CatalogProduct = {
  slug: string;
  messageKey: ProductMessageKey;
  brand: string;
  category: ProductCategory;
  image: string;
  rating: number;
  reviewCount: number;
  soldCount: number;
  badge?: ProductBadge;
  hubRequired: boolean;
  connectivity: string;
  model: string;
  sortOrder: number;
  department?: "electrical" | "elv" | "lights";
  colors?: ProductColorKey[];
  variants?: ProductVariant[];
  specs: ProductSpec[];
  offers: SellerOffer[];
};

// Every offer in this preview represents an already-approved seller listing.
export const productCatalog: CatalogProduct[] = [
  {
    slug: "avatto-3-gang-smart-switch",
    messageKey: "avattoSwitch",
    brand: "AVATTO",
    category: "switches",
    image: "/images/home/products/switch.webp",
    rating: 4.8,
    reviewCount: 326,
    soldCount: 2450,
    badge: "bestSeller",
    hubRequired: false,
    connectivity: "Wi-Fi 2.4 GHz",
    model: "AVT-SW3",
    sortOrder: 8,
    colors: ["black", "white"],
    variants: [
      { id: "one-gang", labelKey: "oneGang", model: "AVT-SW1", price: 520 },
      { id: "two-gang", labelKey: "twoGang", model: "AVT-SW2", price: 980 },
      { id: "three-gang", labelKey: "threeGang", model: "AVT-SW3", price: 1450 },
    ],
    specs: [
      { key: "type", value: "Smart touch switch — 3 gang" },
      { key: "connectivity", value: "Wi-Fi (2.4 GHz)" },
      { key: "control", value: "Touch, mobile app, voice" },
      { key: "voiceAssistants", value: "Amazon Alexa, Google Assistant" },
      { key: "power", value: "100–240V AC, 50/60Hz" },
      { key: "maxLoad", value: "10A per gang" },
      { key: "material", value: "Tempered glass + flame-retardant PC" },
      { key: "dimensions", value: "86 × 86 × 35 mm" },
      { key: "warranty", value: "12 months" },
    ],
    offers: [
      {
        id: "hazer-avatto-switch",
        sellerName: "Aura",
        sellerRating: 4.8,
        price: 1450,
        inStock: true,
        trusted: true,
        deliveryDays: "1–3",
      },
      {
        id: "smartnest-avatto-switch",
        sellerName: "Shelly Egypt",
        sellerRating: 4.6,
        price: 1390,
        inStock: true,
        trusted: false,
        deliveryDays: "2–4",
      },
    ],
  },
  {
    slug: "rgb-smart-bulb-10w",
    messageKey: "rgbBulb",
    brand: "SONOFF",
    category: "lighting",
    image: "/images/home/reference/bulb.webp",
    rating: 4.6,
    reviewCount: 84,
    soldCount: 900,
    badge: "newArrival",
    hubRequired: false,
    connectivity: "Wi-Fi 2.4 GHz",
    model: "AST-RGB10",
    sortOrder: 7,
    colors: ["white"],
    specs: [
      { key: "type", value: "RGB smart LED bulb" },
      { key: "connectivity", value: "Wi-Fi (2.4 GHz)" },
      { key: "power", value: "10W" },
      { key: "brightness", value: "900 lumens" },
      { key: "colorRange", value: "16 million colors" },
      { key: "control", value: "Mobile app, voice, schedules" },
      { key: "compatibility", value: "Alexa, Google Assistant" },
      { key: "warranty", value: "12 months" },
    ],
    offers: [
      {
        id: "aster-rgb-bulb",
        sellerName: "AVATTO Egypt",
        sellerRating: 4.8,
        price: 399,
        inStock: true,
        trusted: true,
        deliveryDays: "1–3",
      },
      {
        id: "hazer-rgb-bulb",
        sellerName: "Aura",
        sellerRating: 4.6,
        price: 425,
        inStock: true,
        trusted: true,
        deliveryDays: "2–4",
      },
    ],
  },
  {
    slug: "indoor-camera-2k",
    messageKey: "indoorCamera",
    brand: "Aqara",
    category: "security",
    image: "/images/home/reference/camera.webp",
    rating: 4.7,
    reviewCount: 128,
    soldCount: 620,
    badge: "bestSeller",
    hubRequired: false,
    connectivity: "Wi-Fi 2.4 GHz",
    model: "DL-CAM2K",
    sortOrder: 6,
    specs: [
      { key: "type", value: "Indoor pan-and-tilt camera" },
      { key: "resolution", value: "2K QHD" },
      { key: "connectivity", value: "Wi-Fi (2.4 GHz)" },
      { key: "nightVision", value: "Infrared night vision" },
      { key: "storage", value: "MicroSD + cloud options" },
      { key: "detection", value: "Motion and sound alerts" },
      { key: "control", value: "Mobile app" },
      { key: "warranty", value: "12 months" },
    ],
    offers: [
      {
        id: "hazer-indoor-camera",
        sellerName: "Aura",
        sellerRating: 4.8,
        price: 1999,
        inStock: true,
        trusted: true,
        deliveryDays: "1–3",
      },
      {
        id: "delta-indoor-camera",
        sellerName: "Aqara",
        sellerRating: 4.6,
        price: 1949,
        inStock: true,
        trusted: true,
        deliveryDays: "2–4",
      },
    ],
  },
  {
    slug: "smart-door-lock",
    messageKey: "smartLock",
    brand: "Aqara",
    category: "security",
    image: "/images/home/reference/lock.webp",
    rating: 4.5,
    reviewCount: 42,
    soldCount: 200,
    hubRequired: false,
    connectivity: "Wi-Fi + Bluetooth",
    model: "HL-LK5",
    sortOrder: 5,
    colors: ["black", "silver"],
    specs: [
      { key: "type", value: "Fingerprint smart door lock" },
      { key: "accessMethods", value: "Fingerprint, PIN, app, key" },
      { key: "connectivity", value: "Wi-Fi + Bluetooth" },
      { key: "users", value: "Up to 100 fingerprints" },
      { key: "battery", value: "Rechargeable battery pack" },
      { key: "emergencyPower", value: "USB-C emergency power" },
      { key: "material", value: "Aluminium alloy" },
      { key: "warranty", value: "12 months" },
    ],
    offers: [
      {
        id: "homelink-smart-lock",
        sellerName: "SONOFF",
        sellerRating: 4.7,
        price: 5250,
        inStock: true,
        trusted: true,
        deliveryDays: "1–3",
      },
      {
        id: "hazer-smart-lock",
        sellerName: "Aura",
        sellerRating: 4.5,
        price: 5390,
        inStock: true,
        trusted: true,
        deliveryDays: "2–4",
      },
    ],
  },
  {
    slug: "smart-motion-sensor",
    messageKey: "motionSensor",
    brand: "Shelly",
    category: "sensors",
    image: "/images/products/smart-motion-sensor.svg",
    rating: 4.6,
    reviewCount: 64,
    soldCount: 310,
    badge: "officialBrand",
    hubRequired: true,
    connectivity: "Zigbee 3.0",
    model: "HZ-PIR01",
    sortOrder: 4,
    specs: [
      { key: "type", value: "PIR motion sensor" },
      { key: "connectivity", value: "Zigbee 3.0" },
      { key: "detectionRange", value: "Up to 7 metres" },
      { key: "detectionAngle", value: "170°" },
      { key: "battery", value: "CR2450 battery" },
      { key: "installation", value: "Indoor, wall or corner mount" },
      { key: "hubRequirement", value: "Compatible Zigbee hub required" },
      { key: "warranty", value: "12 months" },
    ],
    offers: [
      {
        id: "hazer-motion-sensor",
        sellerName: "Aura",
        sellerRating: 4.8,
        price: 799,
        inStock: true,
        trusted: true,
        deliveryDays: "1–3",
      },
      {
        id: "delta-motion-sensor",
        sellerName: "Aqara",
        sellerRating: 4.6,
        price: 760,
        inStock: true,
        trusted: false,
        deliveryDays: "2–4",
      },
    ],
  },
  {
    slug: "smart-curtain-motor",
    messageKey: "curtainMotor",
    brand: "Aqara",
    category: "curtains",
    image: "/images/products/smart-curtain-motor.svg",
    rating: 4.4,
    reviewCount: 29,
    soldCount: 120,
    badge: "newArrival",
    hubRequired: false,
    connectivity: "Wi-Fi 2.4 GHz",
    model: "AST-CM20",
    sortOrder: 3,
    specs: [
      { key: "type", value: "Smart curtain motor" },
      { key: "connectivity", value: "Wi-Fi (2.4 GHz)" },
      { key: "loadCapacity", value: "Up to 45 kg" },
      { key: "noise", value: "Below 35 dB" },
      { key: "control", value: "App, remote, voice" },
      { key: "power", value: "AC 100–240V" },
      { key: "installation", value: "Track-compatible installation" },
      { key: "warranty", value: "12 months" },
    ],
    offers: [
      {
        id: "aster-curtain-motor",
        sellerName: "AVATTO Egypt",
        sellerRating: 4.7,
        price: 3499,
        inStock: false,
        trusted: true,
        deliveryDays: "On request",
      },
      {
        id: "hazer-curtain-motor",
        sellerName: "Aura",
        sellerRating: 4.6,
        price: 3599,
        inStock: false,
        trusted: true,
        deliveryDays: "On request",
      },
    ],
  },
  {
    slug: "smart-home-hub",
    messageKey: "smartHub",
    brand: "Aqara",
    category: "hubs",
    image: "/images/products/smart-home-hub.svg",
    rating: 4.7,
    reviewCount: 51,
    soldCount: 240,
    hubRequired: false,
    connectivity: "Ethernet + Wi-Fi",
    model: "HZ-HUB02",
    sortOrder: 2,
    specs: [
      { key: "type", value: "Multi-protocol smart hub" },
      { key: "connectivity", value: "Ethernet + Wi-Fi" },
      { key: "protocols", value: "Zigbee 3.0, Bluetooth, Wi-Fi" },
      { key: "deviceCapacity", value: "Up to 128 devices" },
      { key: "control", value: "Mobile app and automations" },
      { key: "power", value: "USB-C, 5V" },
      { key: "installation", value: "Indoor tabletop" },
      { key: "warranty", value: "12 months" },
    ],
    offers: [
      {
        id: "hazer-smart-hub",
        sellerName: "Aura",
        sellerRating: 4.8,
        price: 1899,
        inStock: true,
        trusted: true,
        deliveryDays: "1–3",
      },
      {
        id: "aster-smart-hub",
        sellerName: "AVATTO Egypt",
        sellerRating: 4.5,
        price: 1950,
        inStock: true,
        trusted: true,
        deliveryDays: "2–4",
      },
    ],
  },
  {
    slug: "wifi-video-doorbell",
    messageKey: "videoDoorbell",
    brand: "Aqara",
    category: "security",
    image: "/images/products/video-doorbell.svg",
    rating: 4.5,
    reviewCount: 38,
    soldCount: 180,
    badge: "officialBrand",
    hubRequired: false,
    connectivity: "Wi-Fi 2.4 GHz",
    model: "HL-DB2K",
    sortOrder: 1,
    specs: [
      { key: "type", value: "Smart video doorbell" },
      { key: "resolution", value: "2K video" },
      { key: "connectivity", value: "Wi-Fi (2.4 GHz)" },
      { key: "nightVision", value: "Infrared night vision" },
      { key: "audio", value: "Two-way audio" },
      { key: "detection", value: "Motion detection zones" },
      { key: "power", value: "Rechargeable battery" },
      { key: "warranty", value: "12 months" },
    ],
    offers: [
      {
        id: "homelink-video-doorbell",
        sellerName: "SONOFF",
        sellerRating: 4.7,
        price: 2799,
        inStock: true,
        trusted: true,
        deliveryDays: "1–3",
      },
      {
        id: "delta-video-doorbell",
        sellerName: "Aqara",
        sellerRating: 4.6,
        price: 2849,
        inStock: true,
        trusted: false,
        deliveryDays: "2–4",
      },
    ],
  },
  ...marketProducts,
];

// Prefer an available approved offer, then the highest rating, then the lower price.
export function getDefaultOffer(product: CatalogProduct): SellerOffer {
  const sortedOffers = [...product.offers].sort((first, second) => {
    if (first.inStock !== second.inStock) {
      return Number(second.inStock) - Number(first.inStock);
    }

    if (first.sellerRating !== second.sellerRating) {
      return second.sellerRating - first.sellerRating;
    }

    return first.price - second.price;
  });
  const defaultOffer = sortedOffers[0];

  if (!defaultOffer) {
    throw new Error(`Product ${product.slug} must include at least one seller offer.`);
  }

  return defaultOffer;
}

export function isProductInStock(product: CatalogProduct): boolean {
  return product.offers.some((offer) => offer.inStock);
}

export function getProductBySlug(slug: string): CatalogProduct | undefined {
  return productCatalog.find((product) => product.slug === slug);
}

export function getCatalogBrands(): string[] {
  return [...new Set(productCatalog.map((product) => product.brand))].sort((a, b) =>
    a.localeCompare(b),
  );
}
