import type { Metadata } from "next";
import { notFound } from "next/navigation";
import { getTranslations } from "next-intl/server";
import { CompanyProfilePage } from "@/features/companies/components/CompanyProfilePage";
import { companyDirectory, getCompanyBySlug } from "@/features/companies/data/companies.data";

type CompanyPageProps = { params: Promise<{ slug: string }> };

export function generateStaticParams() {
  return companyDirectory.map((company) => ({ slug: company.slug }));
}

export async function generateMetadata({ params }: CompanyPageProps): Promise<Metadata> {
  const { slug } = await params;
  const company = getCompanyBySlug(slug);
  if (!company) return {};
  const t = await getTranslations("Companies");
  return { title: `${company.name} | ${t("profile.metaTitle")}`, description: t(`items.${company.descriptionKey}.description`) };
}

export default async function CompanyPage({ params }: CompanyPageProps) {
  const { slug } = await params;
  const company = getCompanyBySlug(slug);
  if (!company) notFound();
  return <CompanyProfilePage company={company} />;
}
