import type { getAdminCopy } from "../data/admin-portal.data";
import type { AdminLocale, AdminSection } from "./admin-portal.types";
type AdminCopy = ReturnType<typeof getAdminCopy>;

export type AdminSectionContentProps = {
  locale: AdminLocale;
  section: AdminSection;
  copy: AdminCopy;
  query: string;
};
