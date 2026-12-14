"use client";

import { useState } from "react";
import type { AdminLocale, AdminSection } from "../types/admin-portal.types";
import { getAdminCopy } from "../data/admin-portal.data";
import { AdminPortalShell } from "./AdminPortalShell";
import { AdminReferenceWorkspace, isReferenceSection } from "./AdminReferenceWorkspace";
import { AdminSectionContent } from "./AdminSectionContent";

export function AdminWorkspace({
  locale,
  section,
  initialRecordId,
}: {
  locale: AdminLocale;
  section: AdminSection;
  initialRecordId?: string;
}) {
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
      {isReferenceSection(section) ? (
        <AdminReferenceWorkspace
          key={JSON.stringify([locale, section, initialRecordId])}
          locale={locale}
          section={section}
          copy={copy}
          query={searchQuery}
          initialRecordId={initialRecordId}
        />
      ) : (
        <AdminSectionContent
          key={section}
          locale={locale}
          section={section}
          copy={copy}
          query={searchQuery}
        />
      )}
    </AdminPortalShell>
  );
}
