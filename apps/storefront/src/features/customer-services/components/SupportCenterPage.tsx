"use client";

import { useMemo, useState, type FormEvent, type ChangeEvent } from "react";
import {
  ArrowUpRight,
  MessageCircle,
  Paperclip,
  Plus,
  Send,
  Ticket,
} from "lucide-react";
import { useLocale, useTranslations } from "next-intl";
import { Link } from "@/i18n/navigation";
import { useCustomerServices } from "../state/CustomerServicesProvider";
import type { SupportTicket } from "../state/customer-services.types";
import { CustomerPageHeader } from "@/components/customer/CustomerPageHeader";
import styles from "../customer-services.module.css";

const allowedFileExtensions = [".png", ".jpg", ".jpeg", ".pdf"];
const maximumFileSize = 5 * 1024 * 1024;
const maximumFiles = 5;

function formatDate(value: string, locale: string) {
  return new Date(value).toLocaleString(locale === "ar" ? "ar-EG" : "en-EG", {
    dateStyle: "medium",
    timeStyle: "short",
  });
}

export function SupportCenterPage() {
  const t = useTranslations("Support");
  const locale = useLocale();
  const { tickets, createTicket, replyToTicket } = useCustomerServices();
  const [selectedTicketId, setSelectedTicketId] = useState<string | null>(null);
  const [isCreating, setIsCreating] = useState(false);
  const [subject, setSubject] = useState("");
  const [category, setCategory] = useState("orders");
  const [priority, setPriority] = useState<"normal" | "high">("normal");
  const [message, setMessage] = useState("");
  const [reply, setReply] = useState("");
  const [attachmentNames, setAttachmentNames] = useState<string[]>([]);
  const [replyAttachmentNames, setReplyAttachmentNames] = useState<string[]>([]);
  const [fileError, setFileError] = useState<string | null>(null);
  const [formError, setFormError] = useState<string | null>(null);
  const [replyNotice, setReplyNotice] = useState(false);

  const selectedTicket = useMemo(
    () => tickets.find((ticket) => ticket.id === selectedTicketId) ?? null,
    [selectedTicketId, tickets],
  );

  function readAttachmentNames(event: ChangeEvent<HTMLInputElement>, target: "new" | "reply") {
    const files = Array.from(event.target.files ?? []);
    setFileError(null);

    if (files.length > maximumFiles) {
      setFileError(t("validation.tooManyFiles"));
      event.target.value = "";
      return;
    }

    const invalidFile = files.find((file) => {
      const extension = file.name.slice(file.name.lastIndexOf(".")).toLowerCase();
      return file.size > maximumFileSize || !allowedFileExtensions.includes(extension);
    });

    if (invalidFile) {
      setFileError(t("validation.invalidFile"));
      event.target.value = "";
      return;
    }

    const names = files.map((file) => file.name);
    if (target === "new") {
      setAttachmentNames(names);
    } else {
      setReplyAttachmentNames(names);
    }
  }

  function handleCreateTicket(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();

    if (subject.trim().length < 4 || message.trim().length < 10) {
      setFormError(t("validation.messageTooShort"));
      return;
    }

    const ticketId = createTicket({
      subject,
      category,
      priority,
      message,
      attachmentNames,
    });

    setSelectedTicketId(ticketId);
    setIsCreating(false);
    setSubject("");
    setCategory("orders");
    setPriority("normal");
    setMessage("");
    setAttachmentNames([]);
    setFileError(null);
    setFormError(null);
    setReplyNotice(false);
  }

  function handleReply(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (!selectedTicketId || !reply.trim()) return;

    replyToTicket(selectedTicketId, reply, replyAttachmentNames);
    setReply("");
    setReplyAttachmentNames([]);
    setFileError(null);
    setReplyNotice(true);
  }

  function statusClass(ticket: SupportTicket) {
    if (ticket.status === "resolved") return styles.statusResolved;
    if (ticket.status === "inReview") return styles.statusReview;
    return styles.statusOpen;
  }

  return (
    <main className={styles.page}>
      <CustomerPageHeader
        eyebrow={t("eyebrow")}
        title={t("title")}
        description={t("description")}
      />

      <div className={styles.previewBanner}>
        <MessageCircle size={18} />
        <span>{t("previewNotice")}</span>
      </div>

      <div className={styles.supportLayout}>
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

        <section className={`${styles.panel} ${styles.ticketDetailPanel}`}>
          {isCreating ? (
            <>
              <div className={styles.panelHeading}>
                <div>
                  <h2>{t("create.title")}</h2>
                  <p>{t("create.description")}</p>
                </div>
              </div>

              <form className={styles.returnFormStack} onSubmit={handleCreateTicket}>
                <div className={styles.fieldGrid}>
                  <label className={`${styles.field} ${styles.fieldWide}`}>
                    <span>{t("create.subject")}</span>
                    <input
                      required
                      minLength={4}
                      maxLength={100}
                      value={subject}
                      onChange={(event) => {
                        setSubject(event.target.value);
                        setFormError(null);
                      }}
                    />
                  </label>

                  <label className={styles.field}>
                    <span>{t("create.category")}</span>
                    <select value={category} onChange={(event) => setCategory(event.target.value)}>
                      {["orders", "shipping", "payments", "quotations", "account", "products"].map((key) => (
                        <option value={key} key={key}>{t(`categories.${key}`)}</option>
                      ))}
                    </select>
                  </label>

                  <label className={styles.field}>
                    <span>{t("create.priority")}</span>
                    <select
                      value={priority}
                      onChange={(event) => setPriority(event.target.value as "normal" | "high")}
                    >
                      <option value="normal">{t("priorities.normal")}</option>
                      <option value="high">{t("priorities.high")}</option>
                    </select>
                  </label>

                  <label className={`${styles.field} ${styles.fieldWide}`}>
                    <span>{t("create.message")}</span>
                    <textarea
                      required
                      minLength={10}
                      maxLength={1500}
                      value={message}
                      onChange={(event) => {
                        setMessage(event.target.value);
                        setFormError(null);
                      }}
                    />
                    <small className={styles.fieldHint}>{t("create.messageHint", { count: message.length })}</small>
                  </label>
                </div>

                <label className={styles.filePicker}>
                  <span><Paperclip size={15} /> {t("create.attachments")}</span>
                  <input
                    type="file"
                    accept=".png,.jpg,.jpeg,.pdf"
                    multiple
                    onChange={(event) => readAttachmentNames(event, "new")}
                  />
                  <small>{t("create.attachmentHint")}</small>
                </label>

                {attachmentNames.length > 0 && (
                  <div className={styles.attachmentNames}>
                    {attachmentNames.map((name) => <span key={name}><Paperclip size={12} />{name}</span>)}
                  </div>
                )}

                {formError && <p className={styles.fieldError} role="alert">{formError}</p>}
                {fileError && <p className={styles.fieldError} role="alert">{fileError}</p>}

                <div className={styles.buttonRow}>
                  <button type="submit" className={styles.primaryButton}>
                    {t("create.prepare")}
                    <Send size={15} />
                  </button>
                  <button type="button" className={styles.secondaryButton} onClick={() => setIsCreating(false)}>
                    {t("create.cancel")}
                  </button>
                </div>
              </form>
            </>
          ) : selectedTicket ? (
            <>
              <header className={styles.ticketDetailHeader}>
                <div>
                  <small className={styles.eyebrow}>{selectedTicket.id}</small>
                  <h2>{selectedTicket.subject}</h2>
                  <p>{t("createdAt", { date: formatDate(selectedTicket.createdAt, locale) })}</p>
                </div>
                <span className={`${styles.statusPill} ${statusClass(selectedTicket)}`}>
                  {t(`statuses.${selectedTicket.status}`)}
                </span>
              </header>

              <div className={styles.messageList}>
                {selectedTicket.messages.map((ticketMessage) => (
                  <article className={styles.messageBubble} key={ticketMessage.id}>
                    <strong>{t("you")}</strong>
                    <p>{ticketMessage.body}</p>
                    {ticketMessage.attachmentNames.length > 0 && (
                      <div className={styles.attachmentNames}>
                        {ticketMessage.attachmentNames.map((name) => <span key={name}><Paperclip size={12} />{name}</span>)}
                      </div>
                    )}
                    <small>{formatDate(ticketMessage.createdAt, locale)}</small>
                  </article>
                ))}
              </div>

              {replyNotice && (
                <div className={`${styles.notice} ${styles.noticeSuccess}`} role="status">
                  <MessageCircle size={16} />
                  <span>{t("replySaved")}</span>
                </div>
              )}

              <form className={styles.ticketReplyForm} onSubmit={handleReply}>
                <label className={styles.field}>
                  <span>{t("replyLabel")}</span>
                  <textarea
                    required
                    minLength={2}
                    maxLength={1500}
                    value={reply}
                    onChange={(event) => {
                      setReply(event.target.value);
                      setReplyNotice(false);
                    }}
                    placeholder={t("replyPlaceholder")}
                  />
                </label>
                <label className={styles.filePicker}>
                  <span><Paperclip size={15} /> {t("replyAttachment")}</span>
                  <input
                    type="file"
                    accept=".png,.jpg,.jpeg,.pdf"
                    multiple
                    onChange={(event) => readAttachmentNames(event, "reply")}
                  />
                </label>
                {replyAttachmentNames.length > 0 && (
                  <div className={styles.attachmentNames}>
                    {replyAttachmentNames.map((name) => <span key={name}><Paperclip size={12} />{name}</span>)}
                  </div>
                )}
                {fileError && <p className={styles.fieldError} role="alert">{fileError}</p>}
                <div className={styles.buttonRow}>
                  <button type="submit" className={styles.primaryButton}>
                    {t("sendReply")}
                    <Send size={15} />
                  </button>
                  <Link href="/help" className={styles.textLink}>
                    {t("visitHelp")}
                    <ArrowUpRight size={14} />
                  </Link>
                </div>
              </form>
            </>
          ) : (
            <div className={styles.emptyState}>
              <MessageCircle size={28} />
              <strong>{t("select.title")}</strong>
              <p>{t("select.description")}</p>
              <button type="button" className={styles.secondaryButton} onClick={() => setIsCreating(true)}>
                <Plus size={15} />
                {t("newTicket")}
              </button>
            </div>
          )}
        </section>
      </div>
    </main>
  );
}
