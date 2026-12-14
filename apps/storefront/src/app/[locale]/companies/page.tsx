import type { Metadata } from "next";
import { Suspense } from "react";
import { getTranslations } from "next-intl/server";
import { CompaniesDirectoryPage } from "@/features/companies/components/CompaniesDirectoryPage";

type Props = {
  params: Promise<{ locale: string }>;
  searchParams: Promise<{ visualQA?: string | string[] }>;
};

export async function generateMetadata(): Promise<Metadata> {
  const t = await getTranslations("Companies");
  return { title: t("metaTitle"), description: t("metaDescription") };
}

async function CompaniesQaPage({ params, searchParams }: Props) {
  const [{ locale }, { visualQA }] = await Promise.all([params, searchParams]);
  return <CompaniesDirectoryPage referencePreview={locale === "en" && visualQA === "1"} />;
}

export default function CompaniesPage(props: Props) {
  if (process.env.NODE_ENV === "development" && process.env.SOUQ_VISUAL_QA === "1") {
    return (
      <Suspense fallback={<CompaniesDirectoryPage referencePreview={false} />}>
        <CompaniesQaPage {...props} />
      </Suspense>
    );
  }

  return <CompaniesDirectoryPage referencePreview={false} />;
}
