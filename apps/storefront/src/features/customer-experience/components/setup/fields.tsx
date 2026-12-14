"use client";

import styles from "../quotation-setup.module.css";

export type RoomEntry = { id: number; name: string; quantity: number; area: string; notes: string };
export type PropertySetup = { type: string; location: string; size: string; finishing: string };
export type InstallationSetup = { neutral: string; existing: string; notes: string; files: File[] };

export function FieldTitle({ title, hint }: { title: string; hint?: string }) {
  return (
    <span className={styles.fieldTitle}>
      <strong>{title}</strong>
      {hint && <small>{hint}</small>}
    </span>
  );
}
