"use client";

import { useSyncExternalStore } from "react";

export type PreviewAddress = {
  id: string;
  label: "home" | "work" | "other";
  governorate: string;
  city: string;
  street: string;
  building: string;
  floor: string;
  phone: string;
  isDefault: boolean;
};

const empty: PreviewAddress[] = [];
let records: PreviewAddress[] = empty;
const listeners = new Set<() => void>();
const subscribe = (listener: () => void) => {
  listeners.add(listener);
  return () => {
    listeners.delete(listener);
  };
};
const snapshot = () => records;
const serverSnapshot = () => empty;

function publish(next: PreviewAddress[]) {
  records = next;
  listeners.forEach((listener) => listener());
}

export function usePreviewAddresses() {
  const addresses = useSyncExternalStore(subscribe, snapshot, serverSnapshot);
  function save(address: PreviewAddress) {
    const existing = records.some((item) => item.id === address.id);
    const updated = existing
      ? records.map((item) => (item.id === address.id ? address : item))
      : [...records, address];
    if (address.isDefault || updated.length === 1) {
      publish(updated.map((item) => ({ ...item, isDefault: item.id === address.id })));
    } else {
      publish(
        updated.some((item) => item.isDefault)
          ? updated
          : updated.map((item, i) => ({ ...item, isDefault: i === 0 })),
      );
    }
  }
  function remove(id: string) {
    const next = records.filter((item) => item.id !== id);
    publish(
      next.some((item) => item.isDefault)
        ? next
        : next.map((item, i) => ({ ...item, isDefault: i === 0 })),
    );
  }
  return { addresses, save, remove };
}
