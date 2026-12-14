"use client";

import type { AdminSectionContentProps } from "../types/section-props";

import { AdminSettings } from "./AdminSettings";
import { AdminRecords } from "./AdminRecords";
// Overview, commerce and permissions use AdminReferenceWorkspace in AdminWorkspace.
export function AdminSectionContent(props: AdminSectionContentProps) {
  return props.section === "settings" ? <AdminSettings {...props} /> : <AdminRecords {...props} />;
}
