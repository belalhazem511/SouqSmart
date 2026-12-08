"use client";

import { useState } from "react";
import type { AdminLocale, AdminSection } from "../types/admin-portal.types";
import { getAdminCopy } from "../data/admin-portal.data";
import { AdminPortalShell } from "./AdminPortalShell";
import { AdminSectionContent } from "./AdminSectionContent";

export function AdminWorkspace({ locale, section }: { locale: AdminLocale; section: AdminSection }) {
  const copy = getAdminCopy(locale);
  const [searchQuery, setSearchQuery] = useState("");

  return (
    <AdminPortalShell
      locale={locale}
      activeSection={section}
      copy={copy}
      searchQuery={searchQuery}
      onSearchChange={setSearchQuery}
    >
      <AdminSectionContent key={section} locale={locale} section={section} copy={copy} query={searchQuery} />
    </AdminPortalShell>
  );
}
