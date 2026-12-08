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
}: {
  params: Promise<{ locale: string; section: string }>;
}) {
  const { locale, section } = await params;
  if ((locale !== "en" && locale !== "ar") || !resourceSections.includes(section as Exclude<AdminSection, "overview">)) {
    notFound();
  }

  return <AdminWorkspace locale={locale as AdminLocale} section={section as AdminSection} />;
}
