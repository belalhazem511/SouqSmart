"use client";

import { useMemo, useState } from "react";
import {
  ChevronLeft,
  ChevronRight,
  Headphones,
  Layers3,
  MapPin,
  Settings,
  ShieldCheck,
  Wrench,
} from "lucide-react";
import { useLocale, useTranslations } from "next-intl";
import { companyDirectory, type CompanyService } from "../../data/companies.data";
import {
  directoryReferenceFixture,
  directoryReferencePagination,
} from "../../data/directory-reference.fixture";

export type SortMode = "relevant" | "products" | "rating";
export const services: CompanyService[] = [
  "installation",
  "integration",
  "support",
  "warranty",
  "configuration",
  "siteSurvey",
];
export const serviceIcons = {
  installation: Settings,
  integration: Layers3,
  support: Headphones,
  warranty: ShieldCheck,
  configuration: Layers3,
  siteSurvey: MapPin,
};
const PAGE_SIZE = 6;

export function useCompanyDirectory({
  referencePreview = false,
}: { referencePreview?: boolean } = {}) {
  const t = useTranslations("Companies");
  const locale = useLocale();
  const [query, setQuery] = useState("");
  const [region, setRegion] = useState("all");
  const [brand, setBrand] = useState("all");
  const [service, setService] = useState("all");
  const [sort, setSort] = useState<SortMode>("relevant");
  const [page, setPage] = useState(1);
  const brands = useMemo(
    () => [...new Set(companyDirectory.flatMap((company) => company.brandNames))].sort(),
    [],
  );
  const filtered = useMemo(() => {
    const results = companyDirectory.filter(
      (company) =>
        [company.name, t(`cities.${company.city}`), ...company.brandNames]
          .join(" ")
          .toLowerCase()
          .includes(query.trim().toLowerCase()) &&
        (region === "all" || company.region === region) &&
        (brand === "all" || company.brandNames.includes(brand)) &&
        (service === "all" || company.serviceKeys.includes(service as CompanyService)),
    );
    if (sort === "products") results.sort((a, b) => b.productCount - a.productCount);
    if (sort === "rating") results.sort((a, b) => b.rating - a.rating);
    return results;
  }, [brand, region, service, sort, query, t]);
  const totalPages = Math.max(1, Math.ceil(filtered.length / PAGE_SIZE));
  const currentPage = Math.min(page, totalPages);
  const liveCards = filtered
    .slice((currentPage - 1) * PAGE_SIZE, currentPage * PAGE_SIZE)
    .map((company) => ({
      slug: company.slug,
      name: company.name,
      city: t(`cities.${company.city}`),
      description: t(`items.${company.descriptionKey}.description`),
      logo: undefined,
      logoWidth: 180,
      logoHeight: 48,
      art: company.featuredProduct?.image,
      verified: Boolean(company.verified),
      productCount: company.productCount,
      brandCount: company.brandNames.length,
      customers:
        company.customerCount === undefined
          ? "—"
          : new Intl.NumberFormat(locale === "ar" ? "ar-EG" : "en-EG", {
              notation: "compact",
              maximumFractionDigits: 1,
            }).format(company.customerCount),
      services: company.serviceKeys
        .slice(0, 3)
        .map((key) => ({ label: t(`services.${key}`), Icon: serviceIcons[key] || Wrench })),
    }));
  function fixtureIcon(label: string) {
    if (label === "Warranty" || label === "Security Setup" || label === "Site Survey")
      return ShieldCheck;
    if (label === "Installation" || label === "Setup Support") return Settings;
    if (label === "After-Sales" || label === "Support") return Headphones;
    return Layers3;
  }
  const visible = referencePreview
    ? directoryReferenceFixture.map((company) => ({
        slug: company.slug,
        name: company.name,
        city: company.city,
        description: company.description,
        logo: `/images/companies/reference/${company.logo}.webp`,
        logoWidth: company.logoWidth,
        logoHeight: company.logoHeight,
        art: `/images/companies/reference/${company.art}.webp`,
        verified: true,
        productCount: company.productCount,
        brandCount: company.brandCount,
        customers: company.customers,
        services: company.services.map((label) => ({ label, Icon: fixtureIcon(label) })),
      }))
    : liveCards;
  const visibleTotal = referencePreview ? directoryReferencePagination.total : filtered.length;
  const visiblePages = referencePreview ? directoryReferencePagination.pages : totalPages;
  const number = (value: number) =>
    new Intl.NumberFormat(locale === "ar" ? "ar-EG" : "en-EG").format(value);
  const Prev = locale === "ar" ? ChevronRight : ChevronLeft;
  const Next = locale === "ar" ? ChevronLeft : ChevronRight;
  return {
    referencePreview,
    t,
    locale,
    query,
    setQuery,
    region,
    setRegion,
    brand,
    setBrand,
    service,
    setService,
    sort,
    setSort,
    page,
    setPage,
    brands,
    totalPages,
    currentPage,
    visible,
    visibleTotal,
    visiblePages,
    number,
    Prev,
    Next,
  };
}
export type CompanyDirectoryModel = ReturnType<typeof useCompanyDirectory>;
