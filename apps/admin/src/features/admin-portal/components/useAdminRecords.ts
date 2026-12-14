"use client";

import { adminRecords, getAdminSectionTitle } from "../data/admin-portal.data";
import type { AdminRecord, AdminResourceSection } from "../types/admin-portal.types";

import type { AdminSectionContentProps } from "../types/section-props";

import { usePortalRecords } from "@souq-smart/ui";
export function useAdminRecords({ locale, copy, section, query }: AdminSectionContentProps) {
  const isRtl = locale === "ar";
  const page = getAdminSectionTitle(locale, section);
  const initial =
    section === "overview" ? [] : adminRecords[locale][section as AdminResourceSection];
  const table = usePortalRecords<AdminRecord>(initial, query, true);
  return {
    ...table,
    section,
    locale,
    copy,
    isRtl,
    page,
  };
}
export type AdminRecordsModel = ReturnType<typeof useAdminRecords>;
