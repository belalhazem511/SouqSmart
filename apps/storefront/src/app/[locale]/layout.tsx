import type { Metadata } from "next";
import { hasLocale } from "next-intl";
import { NextIntlClientProvider } from "next-intl";
import { getMessages, getTranslations } from "next-intl/server";
import { notFound } from "next/navigation";
import type { ReactNode } from "react";
import "../globals.css";
import { StorefrontChrome } from "@/components/layout/StorefrontChrome";
import { StorefrontFooter } from "@/components/layout/StorefrontFooter";
import { CustomerExperienceProvider } from "@/features/customer-experience/state/CustomerExperienceProvider";
import { CustomerServicesProvider } from "@/features/customer-services/state/CustomerServicesProvider";
import { routing } from "@/i18n/routing";

type LocaleLayoutProps = {
  children: ReactNode;
  params: Promise<{ locale: string }>;
};

export function generateStaticParams() {
  return routing.locales.map((locale) => ({ locale }));
}

export async function generateMetadata({
  params,
}: Pick<LocaleLayoutProps, "params">): Promise<Metadata> {
  const { locale } = await params;

  if (!hasLocale(routing.locales, locale)) {
    notFound();
  }

  const t = await getTranslations({ locale, namespace: "Metadata" });

  return {
    title: t("title"),
    description: t("description"),
  };
}

export default async function LocaleLayout({
  children,
  params,
}: LocaleLayoutProps) {
  const { locale } = await params;

  if (!hasLocale(routing.locales, locale)) {
    notFound();
  }

  const messages = await getMessages();
  const direction = locale === "ar" ? "rtl" : "ltr";

  return (
    <html lang={locale} dir={direction}>
      <body>
        <NextIntlClientProvider messages={messages}>
          <CustomerExperienceProvider>
            <CustomerServicesProvider>
              <StorefrontChrome footer={<StorefrontFooter />}>
                {children}
              </StorefrontChrome>
            </CustomerServicesProvider>
          </CustomerExperienceProvider>
        </NextIntlClientProvider>
      </body>
    </html>
  );
}
