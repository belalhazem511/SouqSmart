import type { Metadata } from "next";
import { getTranslations } from "next-intl/server";
import { CompaniesDirectoryPage } from "@/features/companies/components/CompaniesDirectoryPage";

export async function generateMetadata(): Promise<Metadata> {
  const t = await getTranslations("Companies");
  return { title: t("metaTitle"), description: t("metaDescription") };
}

export default function CompaniesPage() {
  return <CompaniesDirectoryPage />;
}
