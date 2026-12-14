import { Suspense } from "react";
import { notFound } from "next/navigation";
import { AdminWorkspace } from "@/features/admin-portal/components/AdminWorkspace";
import { adminSections } from "@/features/admin-portal/types/admin-portal.types";
import type { AdminLocale, AdminSection } from "@/features/admin-portal/types/admin-portal.types";

const resourceSections = adminSections.filter((section) => section !== "overview");

export function generateStaticParams() {
  return resourceSections.map((section) => ({ section }));
}

export default async function AdminSectionPage({
  params,
  searchParams,
}: {
  params: Promise<{ locale: string; section: string }>;
  searchParams: Promise<{ record?: string | string[] }>;
}) {
  const { locale, section } = await params;
  if ((locale !== "en" && locale !== "ar") || !resourceSections.includes(section as Exclude<AdminSection, "overview">)) {
    notFound();
  }

  return (
    <Suspense fallback={<AdminWorkspace locale={locale as AdminLocale} section={section as AdminSection} />}>
      <RecordWorkspace locale={locale as AdminLocale} section={section as AdminSection} searchParams={searchParams} />
    </Suspense>
  );
}

async function RecordWorkspace({ locale, section, searchParams }: {
  locale: AdminLocale;
  section: AdminSection;
  searchParams: Promise<{ record?: string | string[] }>;
}) {
  const { record } = await searchParams;
  const initialRecordId = typeof record === "string" && record.length <= 128 ? record : undefined;
  return <AdminWorkspace locale={locale} section={section} initialRecordId={initialRecordId} />;
}
