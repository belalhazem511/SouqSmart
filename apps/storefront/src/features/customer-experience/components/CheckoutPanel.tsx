import { Check, Pencil } from "lucide-react";
import type { ReactNode } from "react";
import styles from "./checkout.module.css";
export function StepPanel({
  number,
  title,
  description,
  done,
  active,
  editLabel,
  onEdit,
  children,
}: {
  number: number;
  title: string;
  description: string;
  done?: boolean;
  active?: boolean;
  editLabel?: string;
  onEdit?: () => void;
  children?: ReactNode;
}) {
  return (
    <section className={styles.panel}>
      <header className={styles.panelHeader}>
        <span className={styles.stepIcon} data-done={!!done} data-active={!!active}>
          {done ? <Check size={17} /> : number}
        </span>
        <div>
          <h2>{title}</h2>
          <p>{description}</p>
        </div>
        {onEdit && (
          <button className={styles.edit} type="button" onClick={onEdit}>
            <Pencil size={14} />
            {editLabel}
          </button>
        )}
      </header>
      {children && <div className={styles.panelBody}>{children}</div>}
    </section>
  );
}
