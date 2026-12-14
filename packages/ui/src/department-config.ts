export const categoryOptions = {
  switches: {
    en: "Smart switches",
    ar: "المفاتيح الذكية",
    image: "/images/home/reference/switch.webp",
  },
  lighting: {
    en: "Smart lighting",
    ar: "الإضاءة الذكية",
    image: "/images/home/reference/bulb.webp",
  },
  curtains: {
    en: "Curtain control",
    ar: "التحكم في الستائر",
    image: "/images/home/reference/curtains.webp",
  },
  sensors: { en: "Sensors", ar: "الحساسات", image: "/images/home/reference/sensors.webp" },
  security: { en: "Security", ar: "أنظمة الأمان", image: "/images/home/reference/camera.webp" },
  hubs: {
    en: "Hubs & controllers",
    ar: "وحدات التحكم المركزية",
    image: "/images/home/reference/hubs.webp",
  },
  sockets: {
    en: "Sockets & extensions",
    ar: "البرايز والمشتركات",
    image: "/images/market/socket.png",
  },
  distribution: {
    en: "Power distribution",
    ar: "لوحات التوزيع والقواطع",
    image: "/images/market/breaker.png",
  },
  cables: { en: "Wires & cables", ar: "الأسلاك والكابلات", image: "/images/market/wire.png" },
  networking: {
    en: "Data & networking",
    ar: "الشبكات والبيانات",
    image: "/images/market/network.png",
  },
  intercom: {
    en: "Intercom & access",
    ar: "الإنتركم والتحكم بالدخول",
    image: "/images/market/intercom.png",
  },
  audio: { en: "Audio systems", ar: "أنظمة الصوت", image: "/images/market/audio.png" },
  indoor: { en: "Indoor lighting", ar: "الإضاءة الداخلية", image: "/images/market/pendant.png" },
  outdoor: { en: "Outdoor lighting", ar: "الإضاءة الخارجية", image: "/images/market/sconce.png" },
} as const;
export type CategoryId = keyof typeof categoryOptions;
export type StoreDepartment = { id: string; en: string; ar: string; categories: CategoryId[] };
export const defaultDepartments: StoreDepartment[] = [
  {
    id: "smart",
    en: "Smart home",
    ar: "المنزل الذكي",
    categories: ["switches", "lighting", "curtains", "sensors", "security", "hubs"],
  },
  { id: "lights", en: "Lighting", ar: "الإضاءة", categories: ["lighting", "indoor", "outdoor"] },
  {
    id: "electrical",
    en: "Electrical",
    ar: "الكهرباء",
    categories: ["cables", "sockets", "distribution"],
  },
  {
    id: "elv",
    en: "Light current",
    ar: "التيار الخفيف",
    categories: ["intercom", "networking", "audio"],
  },
  { id: "security", en: "Security", ar: "أنظمة الأمان", categories: ["security"] },
  {
    id: "networking",
    en: "Data & networking",
    ar: "الشبكات والبيانات",
    categories: ["networking"],
  },
];
// The first category supplies the thumbnail. Ignore malformed browser data.
function validEntry(row: StoreDepartment) {
  return (
    row &&
    [row.id, row.en, row.ar].every(
      (text) => typeof text === "string" && text.trim().length > 0 && text.length <= 64,
    ) &&
    Array.isArray(row.categories) &&
    row.categories.length > 0 &&
    row.categories.length <= Object.keys(categoryOptions).length &&
    new Set(row.categories).size === row.categories.length &&
    row.categories.every((key) => typeof key === "string" && Object.hasOwn(categoryOptions, key))
  );
}
export function readDepartments(raw: string | null): StoreDepartment[] {
  if (!raw || raw.length > 128000) return defaultDepartments;
  try {
    const list = JSON.parse(raw);
    if (
      Array.isArray(list) &&
      list.every(validEntry) &&
      new Set(list.map((row) => row.id)).size === list.length
    )
      return list;
  } catch {
    /* Use the original menu when storage cannot be decoded. */
  }
  return defaultDepartments;
}
