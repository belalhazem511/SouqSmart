"use client";

import { useEffect } from "react";
import type { AdminLocale } from "@/features/admin-portal/types/admin-portal.types";

export function LocaleDocumentAttributes({ locale }: { locale: AdminLocale }) {
  useEffect(() => {
    document.documentElement.lang = locale;
    document.documentElement.dir = locale === "ar" ? "rtl" : "ltr";
  }, [locale]);

  return null;
}
