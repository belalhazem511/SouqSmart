import type { Metadata } from "next";
import { notFound } from "next/navigation";
import type { ReactNode } from "react";
import "../globals.css";
import type { CompanyLocale } from "@/features/company-portal/types/company-portal.types";

const locales: CompanyLocale[] = ["en", "ar"];

export const metadata: Metadata = {
  title: {
    default: "SouqSmart Company Portal",
    template: "%s | SouqSmart Company",
  },
  description: "SouqSmart approved vendor workspace.",
};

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
    <html lang={activeLocale} dir={activeLocale === "ar" ? "rtl" : "ltr"}>
      <body>{children}</body>
    </html>
  );
}
