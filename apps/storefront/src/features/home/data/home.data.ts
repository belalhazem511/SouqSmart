export type CompanyPreview = {
  name: string;
  initial: string;
  tone: "blue" | "teal" | "red" | "violet" | "navy";
};

export type BrandPreview = {
  name: string;
  tone: "blue" | "dark" | "orange" | "green";
};

export type CategoryPreview = {
  key: "switches" | "lighting" | "curtains" | "sensors" | "security" | "hubs";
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
  { name: "Hazer", initial: "H", tone: "blue" },
  { name: "Aster", initial: "A", tone: "teal" },
  { name: "Delta", initial: "D", tone: "red" },
  { name: "Nova", initial: "N", tone: "violet" },
  { name: "HomeLink", initial: "H", tone: "navy" },
];

export const brandPreviews: BrandPreview[] = [
  { name: "AVATTO", tone: "orange" },
  { name: "Aqara", tone: "blue" },
  { name: "SONOFF", tone: "dark" },
  { name: "Shelly", tone: "green" },
];

export const categoryPreviews: CategoryPreview[] = [
  { key: "switches", tone: "blue" },
  { key: "lighting", tone: "yellow" },
  { key: "curtains", tone: "purple" },
  { key: "sensors", tone: "green" },
  { key: "security", tone: "pink" },
  { key: "hubs", tone: "sky" },
];

// Illustrative preview data only. Live prices, stock and ratings will come from the API.
export const productPreviews: ProductPreview[] = [
  {
    id: "switch",
    slug: "avatto-3-gang-smart-switch",
    brand: "AVATTO",
    price: 1450,
    image: "/images/products/smart-switch.svg",
    category: "switches",
  },
  {
    id: "bulb",
    slug: "rgb-smart-bulb-10w",
    brand: "Aster",
    price: 399,
    image: "/images/products/rgb-bulb.svg",
    category: "lighting",
  },
  {
    id: "camera",
    slug: "indoor-camera-2k",
    brand: "Delta",
    price: 1999,
    image: "/images/products/indoor-camera.svg",
    category: "security",
  },
  {
    id: "lock",
    slug: "smart-door-lock",
    brand: "HomeLink",
    price: 5250,
    image: "/images/products/smart-lock.svg",
    category: "security",
  },
];
