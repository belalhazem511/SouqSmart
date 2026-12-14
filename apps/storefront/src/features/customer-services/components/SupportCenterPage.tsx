"use client";

import { MessageCircle } from "lucide-react";
import { Link } from "@/i18n/navigation";
import styles from "../customer-services.module.css";

import { useSupportCenter } from "./support/useSupportCenter";
import { TicketList } from "./support/TicketList";
import { TicketDetails } from "./support/TicketDetails";
export function SupportCenterPage() {
  const model = useSupportCenter();
  const { t } = model;
  return (
    <main className={styles.page}>
      <header className={styles.supportHero}>
        <div>
          <MessageCircle size={30} />
          <h1>{t("title")}</h1>
          <p>{t("description")}</p>
        </div>
        <Link href="/help" className={styles.secondaryButton}>
          {t("visitHelp")}
        </Link>
      </header>

      <div className={styles.previewBanner}>
        <MessageCircle size={18} />
        <span>{t("previewNotice")}</span>
      </div>

      <div className={styles.supportLayout}>
        <TicketList model={model} />

        <TicketDetails model={model} />
      </div>
    </main>
  );
}
