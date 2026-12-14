"use client";

import { Icon } from "@souq-smart/ui";
import type { CompanyStatus } from "../types/company-portal.types";
import styles from "../company-portal.module.css";

export function StatusPill({ status, label }: { status: CompanyStatus; label: string }) {
  return <span className={`${styles.statusPill} ${styles[`status_${status}`]}`}>{label}</span>;
}

export function Toast({
  message,
  onClose,
  closeLabel,
}: {
  message: string;
  onClose: () => void;
  closeLabel: string;
}) {
  return (
    <div className={styles.toast} role="status">
      <Icon name="check-circle" size={16} />
      {message}
      <button type="button" onClick={onClose} aria-label={closeLabel}>
        <Icon name="x" size={14} />
      </button>
    </div>
  );
}
