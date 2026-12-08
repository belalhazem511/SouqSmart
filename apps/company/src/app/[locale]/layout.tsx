import { notFound } from "next/navigation";
import type { ReactNode } from "react";
import { LocaleDocumentAttributes } from "@/components/layout/LocaleDocumentAttributes";
import type { CompanyLocale } from "@/features/company-portal/types/company-portal.types";

const locales: CompanyLocale[] = ["en", "ar"];

export function generateStaticParams() {
  return locales.map((locale) => ({ locale }));
}

export default async function CompanyLocaleLayout({
  children,
  params,
}: {
  children: ReactNode;
  params: Promise<{ locale: string }>;
}) {
  const { locale } = await params;
  if (!locales.includes(locale as CompanyLocale)) notFound();
  const activeLocale = locale as CompanyLocale;

  return (
    <div lang={activeLocale} dir={activeLocale === "ar" ? "rtl" : "ltr"}>
      <LocaleDocumentAttributes locale={activeLocale} />
      {children}
    </div>
  );
}
