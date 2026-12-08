import { notFound } from "next/navigation";
import { AdminWorkspace } from "@/features/admin-portal/components/AdminWorkspace";
import type { AdminLocale } from "@/features/admin-portal/types/admin-portal.types";

export default async function AdminOverviewPage({ params }: { params: Promise<{ locale: string }> }) {
  const { locale } = await params;
  if (locale !== "en" && locale !== "ar") notFound();
  return <AdminWorkspace locale={locale as AdminLocale} section="overview" />;
}
