import { productCatalog } from "../../products/data/products.data";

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

export const brandPreviews: BrandPreview[] = [
  { name: "AVATTO", image: "/images/home/reference/avatto.webp", tone: "orange" },
  { name: "Aqara", image: "/images/home/reference/aqara.webp", tone: "blue" },
  { name: "SONOFF", image: "/images/home/reference/sonoff.webp", tone: "dark" },
  { name: "Shelly", image: "/images/home/reference/shelly.webp", tone: "green" },
];

export const categoryPreviews: CategoryPreview[] = [
  { key: "switches", image: "/images/home/reference/switches.webp", tone: "blue" },
  { key: "lighting", image: "/images/home/reference/lighting.webp", tone: "yellow" },
  { key: "curtains", image: "/images/home/reference/curtains.webp", tone: "purple" },
  { key: "sensors", image: "/images/home/reference/sensors.webp", tone: "green" },
  { key: "security", image: "/images/home/reference/security.webp", tone: "pink" },
  { key: "hubs", image: "/images/home/reference/hubs.webp", tone: "sky" },
];

// Change the display order here. The catalog owns all commercial details.
const featuredSlugs = [
  "avatto-3-gang-smart-switch",
  "rgb-smart-bulb-10w",
  "indoor-camera-2k",
  "smart-door-lock",
];
export const productPreviews = featuredSlugs.flatMap((slug) =>
  productCatalog.filter((product) => product.slug === slug),
);
