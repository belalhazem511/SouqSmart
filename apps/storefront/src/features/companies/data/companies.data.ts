import { productCatalog, type CatalogProduct } from "@/features/products/data/products.data";

export type CompanyService =
  "installation" | "integration" | "support" | "warranty" | "configuration" | "siteSurvey";
export type CompanyTone = "blue" | "teal" | "red" | "violet" | "navy";

export type CompanyProfile = {
  slug: string;
  name: string;
  initial: string;
  tone: CompanyTone;
  city: string;
  region: "Cairo" | "Giza" | "Alexandria";
  descriptionKey: string;
  aboutKey: string;
  serviceKeys: CompanyService[];
  serviceAreas: string[];
  customerCount?: number;
  verified?: boolean;
};

const companyProfiles: CompanyProfile[] = [
  {
    slug: "hazer",
    name: "Aura",
    initial: "A",
    tone: "blue",
    city: "Cairo",
    region: "Cairo",
    descriptionKey: "hazer",
    aboutKey: "hazer",
    serviceKeys: ["installation", "integration", "support", "warranty"],
    serviceAreas: ["Cairo", "New Cairo", "Giza", "6th of October", "Sheikh Zayed", "Alexandria"],
  },
  {
    slug: "aster",
    name: "AVATTO Egypt",
    initial: "A",
    tone: "teal",
    city: "Giza",
    region: "Giza",
    descriptionKey: "aster",
    aboutKey: "aster",
    serviceKeys: ["installation", "configuration", "warranty"],
    serviceAreas: ["Giza", "Cairo", "6th of October", "Sheikh Zayed"],
  },
  {
    slug: "delta",
    name: "Aqara",
    initial: "A",
    tone: "red",
    city: "Alexandria",
    region: "Alexandria",
    descriptionKey: "delta",
    aboutKey: "delta",
    serviceKeys: ["installation", "support", "warranty"],
    serviceAreas: ["Alexandria", "Cairo", "Beheira"],
  },
  {
    slug: "homelink",
    name: "SONOFF",
    initial: "S",
    tone: "navy",
    city: "6th of October",
    region: "Giza",
    descriptionKey: "homelink",
    aboutKey: "homelink",
    serviceKeys: ["siteSurvey", "installation", "integration", "support"],
    serviceAreas: ["6th of October", "Sheikh Zayed", "Giza", "Cairo"],
  },
  {
    slug: "smartnest",
    name: "Shelly Egypt",
    initial: "S",
    tone: "violet",
    city: "New Cairo",
    region: "Cairo",
    descriptionKey: "smartnest",
    aboutKey: "smartnest",
    serviceKeys: ["installation", "configuration", "support"],
    serviceAreas: ["New Cairo", "Cairo", "Nasr City"],
  },
];

export function getCompanyProducts(companyName: string): CatalogProduct[] {
  return productCatalog.filter((product) =>
    product.offers.some((offer) => offer.sellerName.toLowerCase() === companyName.toLowerCase()),
  );
}

export function getCompanyBrands(companyName: string): string[] {
  return [...new Set(getCompanyProducts(companyName).map((product) => product.brand))].sort(
    (a, b) => a.localeCompare(b),
  );
}

export const companyDirectory = companyProfiles
  .map((company) => {
    const products = getCompanyProducts(company.name);
    return {
      ...company,
      productCount: products.length,
      brandNames: getCompanyBrands(company.name),
      rating: products.length
        ? products.reduce((total, product) => {
            const offer = product.offers.find(
              (item) => item.sellerName.toLowerCase() === company.name.toLowerCase(),
            );
            return total + (offer?.sellerRating ?? 0);
          }, 0) / products.length
        : 0,
      featuredProduct: [...products].sort((a, b) => b.rating - a.rating)[0],
    };
  })
  .filter((company) => company.productCount > 0);

export type CompanyDirectoryItem = (typeof companyDirectory)[number];

export function getCompanyBySlug(slug: string): CompanyDirectoryItem | undefined {
  return companyDirectory.find((company) => company.slug === slug);
}

export type BrandDirectoryItem = {
  slug: string;
  name: string;
  tone: "blue" | "dark" | "orange" | "green" | "violet" | "red";
  productCount: number;
  categoryCount: number;
  companies: string[];
  featuredProduct: CatalogProduct;
};

const brandTones: Record<string, BrandDirectoryItem["tone"]> = {
  AVATTO: "orange",
  Aqara: "blue",
  SONOFF: "dark",
  Shelly: "green",
};

function toSlug(value: string): string {
  return value
    .toLowerCase()
    .replace(/[^a-z0-9]+/g, "-")
    .replace(/^-|-$/g, "");
}

export const brandDirectory: BrandDirectoryItem[] = [
  ...new Set(productCatalog.map((product) => product.brand)),
]
  .map((brand) => {
    const products = productCatalog.filter((product) => product.brand === brand);
    const companies = [
      ...new Set(products.flatMap((product) => product.offers.map((offer) => offer.sellerName))),
    ].sort();
    const firstProduct = [...products].sort((a, b) => b.rating - a.rating)[0];
    return {
      slug: toSlug(brand),
      name: brand,
      tone: brandTones[brand] ?? "blue",
      productCount: products.length,
      categoryCount: new Set(products.map((product) => product.category)).size,
      companies,
      featuredProduct: firstProduct,
    };
  })
  .sort((a, b) => b.productCount - a.productCount || a.name.localeCompare(b.name));
