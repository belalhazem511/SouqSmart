import { notFound } from "next/navigation";
import type { ReactNode } from "react";
import { LocaleDocumentAttributes } from "@/components/layout/LocaleDocumentAttributes";
import type { AdminLocale } from "@/features/admin-portal/types/admin-portal.types";

const locales: AdminLocale[] = ["en", "ar"];

export function generateStaticParams() {
  return locales.map((locale) => ({ locale }));
}

export default async function AdminLocaleLayout({
  children,
  params,
}: {
  children: ReactNode;
  params: Promise<{ locale: string }>;
}) {
  const { locale } = await params;
  if (!locales.includes(locale as AdminLocale)) notFound();
  const activeLocale = locale as AdminLocale;

  return (
    <div lang={activeLocale} dir={activeLocale === "ar" ? "rtl" : "ltr"}>
      <LocaleDocumentAttributes locale={activeLocale} />
      {children}
    </div>
  );
}
