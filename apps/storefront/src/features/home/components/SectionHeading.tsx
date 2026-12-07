import styles from "../home.module.css";

type SectionHeadingProps = {
  title: string;
  description: string;
  eyebrow?: string;
};

export function SectionHeading({
  title,
  description,
  eyebrow,
}: SectionHeadingProps) {
  return (
    <div className={styles.sectionHeading}>
      <div className={styles.sectionHeadingCopy}>
        {eyebrow && <span className={styles.sectionEyebrow}>{eyebrow}</span>}
        <h2 className={styles.sectionTitle}>{title}</h2>
        <p className={styles.sectionDescription}>{description}</p>
      </div>
    </div>
  );
}
