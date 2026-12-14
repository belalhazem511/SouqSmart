import { useSyncExternalStore } from "react";
import { readDepartments, type StoreDepartment } from "@souq-smart/ui";

const storageKey = "souqsmart.departments.v1";
function snapshot() {
  try {
    return localStorage.getItem(storageKey);
  } catch {
    return null;
  }
}
function subscribe(listener: () => void) {
  window.addEventListener("storage", listener);
  window.addEventListener("pageshow", listener);
  return () => {
    window.removeEventListener("storage", listener);
    window.removeEventListener("pageshow", listener);
  };
}
export function useDepartments() {
  return readDepartments(useSyncExternalStore(subscribe, snapshot, () => null));
}
export function departmentUrl({ categories }: StoreDepartment) {
  const query = new URLSearchParams();
  for (const category of categories) query.append("category", category);
  return "/products?" + query;
}
