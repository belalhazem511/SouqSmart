import type { ReactNode } from "react";
import { Pencil, type LucideIcon } from "lucide-react";
import s from "./quotation-records.module.css";

export function QuotePanel({
  title,
  icon: Icon,
  subtitle,
  action,
  onEdit,
  children,
}: {
  title: string;
  icon?: LucideIcon;
  subtitle?: string;
  action?: string;
  onEdit?: () => void;
  children: ReactNode;
}) {
  return (
    <section className={s.panel}>
      <header className={s.panelHeader}>
        {Icon && (
          <span className={s.panelIcon}>
            <Icon size={24} />
          </span>
        )}
        <div className={s.panelCopy}>
          <h2>{title}</h2>
          {subtitle && <p>{subtitle}</p>}
        </div>
        {onEdit && (
          <button type="button" className={s.outline} onClick={onEdit}>
            <Pencil size={14} />
            {action}
          </button>
        )}
      </header>
      {children}
    </section>
  );
}
export function QuoteFacts({
  items,
}: {
  items: { label: string; value: string; icon?: LucideIcon }[];
}) {
  return (
    <dl className={s.facts}>
      {items.map(({ label, value, icon: Icon }) => (
        <div key={label}>
          {Icon && <Icon size={24} />}
          <div>
            <dt>{label}</dt>
            <dd>{value}</dd>
          </div>
        </div>
      ))}
    </dl>
  );
}
