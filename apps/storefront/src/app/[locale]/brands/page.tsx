import type { Metadata } from "next";
import { getTranslations } from "next-intl/server";
import { BrandsDirectoryPage } from "@/features/companies/components/BrandsDirectoryPage";
import { brandDirectory } from "@/features/companies/data/companies.data";

export async function generateMetadata(): Promise<Metadata> {
  const t = await getTranslations("Brands");
  return { title: t("metaTitle"), description: t("metaDescription") };
}

export default function BrandsPage() {
  return <BrandsDirectoryPage brands={brandDirectory} />;
}
