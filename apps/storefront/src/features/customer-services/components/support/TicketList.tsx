"use client";

import { Plus, Ticket } from "lucide-react";
import styles from "../../customer-services.module.css";

import { type SupportCenterModel } from "./useSupportCenter";
import { formatDate } from "./useSupportCenter";
export function TicketList({ model }: { model: SupportCenterModel }) {
  const {
    t,
    locale,
    tickets,
    selectedTicketId,
    setSelectedTicketId,
    setIsCreating,

    setFileError,
    setFormError,
    setReplyNotice,
    statusClass,
  } = model;
  return (
    <>
      <section className={`${styles.panel} ${styles.ticketListPanel}`}>
        <div className={styles.panelHeading}>
          <div>
            <h2>{t("yourTickets")}</h2>
            <p>{t("ticketCount", { count: tickets.length })}</p>
          </div>
          <button
            type="button"
            className={styles.primaryButton}
            onClick={() => {
              setIsCreating((current) => !current);
              setFileError(null);
              setFormError(null);
            }}
          >
            <Plus size={16} />
            {t("newTicket")}
          </button>
        </div>

        {tickets.length > 0 ? (
          <div className={styles.ticketList}>
            {tickets.map((ticket) => (
              <button
                type="button"
                className={`${styles.ticketRow} ${selectedTicketId === ticket.id ? styles.ticketRowActive : ""}`}
                key={ticket.id}
                onClick={() => {
                  setSelectedTicketId(ticket.id);
                  setIsCreating(false);
                  setReplyNotice(false);
                }}
                aria-pressed={selectedTicketId === ticket.id}
              >
                <span className={styles.ticketRowTop}>
                  <small>{ticket.id}</small>
                  <span className={`${styles.statusPill} ${statusClass(ticket)}`}>
                    {t(`statuses.${ticket.status}`)}
                  </span>
                </span>
                <strong>{ticket.subject}</strong>
                <span className={styles.ticketRowBottom}>
                  <small>{t(`categories.${ticket.category}`)}</small>
                  <small>{formatDate(ticket.createdAt, locale)}</small>
                </span>
              </button>
            ))}
          </div>
        ) : (
          <div className={styles.emptyState}>
            <Ticket size={27} />
            <strong>{t("empty.title")}</strong>
            <p>{t("empty.description")}</p>
          </div>
        )}
      </section>
    </>
  );
}
