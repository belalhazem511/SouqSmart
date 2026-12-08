import { notFound } from "next/navigation";
import { CompanyWorkspace } from "@/features/company-portal/components/CompanyWorkspace";
import { companySections } from "@/features/company-portal/types/company-portal.types";
import type { CompanyLocale, CompanySection } from "@/features/company-portal/types/company-portal.types";

const resourceSections = companySections.filter((section) => section !== "overview");

export function generateStaticParams() {
  return resourceSections.map((section) => ({ section }));
}

export default async function CompanySectionPage({
  params,
}: {
  params: Promise<{ locale: string; section: string }>;
}) {
  const { locale, section } = await params;
  if ((locale !== "en" && locale !== "ar") || !resourceSections.includes(section as Exclude<CompanySection, "overview">)) {
    notFound();
  }

  return <CompanyWorkspace locale={locale as CompanyLocale} section={section as CompanySection} />;
}
