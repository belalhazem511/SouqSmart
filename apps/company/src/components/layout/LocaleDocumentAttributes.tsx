"use client";

import { useEffect } from "react";
import type { CompanyLocale } from "@/features/company-portal/types/company-portal.types";

export function LocaleDocumentAttributes({ locale }: { locale: CompanyLocale }) {
  useEffect(() => {
    document.documentElement.lang = locale;
    document.documentElement.dir = locale === "ar" ? "rtl" : "ltr";
  }, [locale]);

  return null;
}
