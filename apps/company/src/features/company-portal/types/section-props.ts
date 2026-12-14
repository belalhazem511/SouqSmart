import type { getCompanyCopy } from "../data/company-portal.data";
import type { CompanyLocale, CompanySection } from "./company-portal.types";
type CompanyCopy = ReturnType<typeof getCompanyCopy>;

export type CompanySectionContentProps = {
  locale: CompanyLocale;
  section: CompanySection;
  copy: CompanyCopy;
  query: string;
};
