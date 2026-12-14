"use client";

import type { CompanySectionContentProps } from "../types/section-props";

import { CompanyOverview } from "./CompanyOverview";
import { CompanyProfile } from "./CompanyProfile";
import { CompanyInstallation } from "./CompanyInstallation";
import { CompanyRecords } from "./CompanyRecords";
export function CompanySectionContent(props: CompanySectionContentProps) {
  switch (props.section) {
    case "overview":
      return <CompanyOverview {...props} />;
    case "profile":
      return <CompanyProfile {...props} />;
    case "installation":
      return <CompanyInstallation {...props} />;
    default:
      return <CompanyRecords {...props} />;
  }
}
