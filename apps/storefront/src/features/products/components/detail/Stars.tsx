"use client";

import { Star } from "lucide-react";
import styles from "../../product-detail-reference.module.css";

export function Stars({ count = 5 }: { count?: number }) {
  return (
    <span className={styles.stars} aria-hidden="true">
      {[1, 2, 3, 4, 5].map((i) => (
        <Star
          key={i}
          size={18}
          fill="currentColor"
          className={i <= count ? styles.gold : styles.gray}
        />
      ))}
    </span>
  );
}
