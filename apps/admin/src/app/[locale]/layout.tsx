import type { Metadata } from "next";
import { notFound } from "next/navigation";
import type { ReactNode } from "react";
import "../globals.css";
import type { AdminLocale } from "@/features/admin-portal/types/admin-portal.types";

const locales: AdminLocale[] = ["en", "ar"];

export const metadata: Metadata = {
  title: {
    default: "SouqSmart Admin Portal",
    template: "%s | SouqSmart Admin",
  },
  description: "SouqSmart platform administration workspace.",
};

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
    <html lang={activeLocale} dir={activeLocale === "ar" ? "rtl" : "ltr"}>
      <body>{children}</body>
    </html>
  );
}
