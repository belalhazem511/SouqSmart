"use client";

import { useState } from "react";
import type { CompanyLocale, CompanySection } from "../types/company-portal.types";
import { getCompanyCopy } from "../data/company-portal.data";
import { CompanyPortalShell } from "./CompanyPortalShell";
import { CompanySectionContent } from "./CompanySectionContent";

export function CompanyWorkspace({
  locale,
  section,
}: {
  locale: CompanyLocale;
  section: CompanySection;
}) {
  const copy = getCompanyCopy(locale);
  const [searchQuery, setSearchQuery] = useState("");

  return (
    <CompanyPortalShell
      locale={locale}
      activeSection={section}
      copy={copy}
      searchQuery={searchQuery}
      onSearchChange={setSearchQuery}
    >
      <CompanySectionContent
        key={section}
        locale={locale}
        section={section}
        copy={copy}
        query={searchQuery}
      />
    </CompanyPortalShell>
  );
}
