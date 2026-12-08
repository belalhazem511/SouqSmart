import { notFound } from "next/navigation";
import { CompanyWorkspace } from "@/features/company-portal/components/CompanyWorkspace";
import type { CompanyLocale } from "@/features/company-portal/types/company-portal.types";

export default async function CompanyOverviewPage({ params }: { params: Promise<{ locale: string }> }) {
  const { locale } = await params;
  if (locale !== "en" && locale !== "ar") notFound();
  return <CompanyWorkspace locale={locale as CompanyLocale} section="overview" />;
}
