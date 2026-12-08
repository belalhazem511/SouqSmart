export type CompanyPreview = {
  name: string;
  slug: string;
  initial: string;
  image: string;
  tone: "blue" | "teal" | "red" | "violet" | "navy";
};

export type BrandPreview = {
  name: string;
  image: string;
  tone: "blue" | "dark" | "orange" | "green";
};

export type CategoryPreview = {
  key: "switches" | "lighting" | "curtains" | "sensors" | "security" | "hubs";
  image: string;
  tone: "blue" | "yellow" | "purple" | "green" | "pink" | "sky";
};

export type ProductPreview = {
  id: "switch" | "bulb" | "camera" | "lock";
  slug: string;
  brand: string;
  price: number;
  image: string;
  category: string;
};

export const companyPreviews: CompanyPreview[] = [
  { name: "Aura", slug: "hazer", image: "/images/demo/aura-fallback.svg", initial: "A", tone: "blue" },
  { name: "AVATTO Egypt", slug: "aster", image: "/images/demo/avatto-fallback.svg", initial: "A", tone: "teal" },
  { name: "Aqara", slug: "delta", image: "/images/demo/aqara-fallback.svg", initial: "A", tone: "red" },
  { name: "Shelly Egypt", slug: "smartnest", image: "/images/demo/shelly-fallback.svg", initial: "S", tone: "violet" },
  { name: "SONOFF", slug: "homelink", image: "/images/demo/sonoff-fallback.svg", initial: "S", tone: "navy" },
];

export const brandPreviews: BrandPreview[] = [
  { name: "AVATTO", image: "/images/demo/avatto-fallback.svg", tone: "orange" },
  { name: "Aqara", image: "/images/demo/aqara-fallback.svg", tone: "blue" },
  { name: "SONOFF", image: "/images/demo/sonoff-fallback.svg", tone: "dark" },
  { name: "Shelly", image: "/images/demo/shelly-fallback.svg", tone: "green" },
];

export const categoryPreviews: CategoryPreview[] = [
  { key: "switches", image: "/images/home/categories/switches.webp", tone: "blue" },
  { key: "lighting", image: "/images/home/categories/lighting.webp", tone: "yellow" },
  { key: "curtains", image: "/images/home/categories/curtains.webp", tone: "purple" },
  { key: "sensors", image: "/images/home/categories/sensors.webp", tone: "green" },
  { key: "security", image: "/images/home/categories/security.webp", tone: "pink" },
  { key: "hubs", image: "/images/home/categories/hubs.webp", tone: "sky" },
];

// Illustrative preview data only. Live prices, stock and ratings will come from the API.
export const productPreviews: ProductPreview[] = [
  {
    id: "switch",
    slug: "avatto-3-gang-smart-switch",
    brand: "AVATTO",
    price: 1450,
    image: "/images/home/products/switch.webp",
    category: "switches",
  },
  {
    id: "bulb",
    slug: "rgb-smart-bulb-10w",
    brand: "SONOFF",
    price: 399,
    image: "/images/home/products/bulb.webp",
    category: "lighting",
  },
  {
    id: "camera",
    slug: "indoor-camera-2k",
    brand: "Aqara",
    price: 1999,
    image: "/images/home/products/camera.webp",
    category: "security",
  },
  {
    id: "lock",
    slug: "smart-door-lock",
    brand: "Aqara",
    price: 5250,
    image: "/images/home/products/lock.webp",
    category: "security",
  },
];
