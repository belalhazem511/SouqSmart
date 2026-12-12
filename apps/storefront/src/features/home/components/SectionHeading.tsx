import { ArrowRight } from "lucide-react";
import { Link } from "@/i18n/navigation";
import styles from "../home.module.css";

type SectionHeadingProps = {
  title: string;
  description: string;
  eyebrow?: string;
  action?: { href: string; label: string };
};

export function SectionHeading({
  title,
  description,
  eyebrow,
  action,
}: SectionHeadingProps) {
  return (
    <div className={styles.sectionHeading}>
      <div className={styles.sectionHeadingCopy}>
        {eyebrow && <span className={styles.sectionEyebrow}>{eyebrow}</span>}
        <h2 className={styles.sectionTitle}>{title}</h2>
        <p className={styles.sectionDescription}>{description}</p>
      </div>
      {action && (
        <Link href={action.href} className={styles.sectionAction}>
          <span>{action.label}</span>
          <ArrowRight size={15} aria-hidden="true" />
        </Link>
      )}
    </div>
  );
}
