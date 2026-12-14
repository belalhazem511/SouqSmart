"use client";

import { ArrowUpRight, MessageCircle, Paperclip, Plus, Send } from "lucide-react";
import { Link } from "@/i18n/navigation";
import styles from "../../customer-services.module.css";

import { type SupportCenterModel } from "./useSupportCenter";
import { formatDate } from "./useSupportCenter";
export function TicketDetails({ model }: { model: SupportCenterModel }) {
  const {
    t,
    locale,
    isCreating,
    setIsCreating,
    subject,
    setSubject,
    category,
    setCategory,
    priority,
    setPriority,
    message,
    setMessage,
    reply,
    setReply,
    attachmentNames,
    replyAttachmentNames,
    fileError,
    formError,
    setFormError,
    replyNotice,
    setReplyNotice,
    selectedTicket,
    readAttachmentNames,
    handleCreateTicket,
    handleReply,
    statusClass,
  } = model;
  return (
    <>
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
                    {["orders", "shipping", "payments", "quotations", "account", "products"].map(
                      (key) => (
                        <option value={key} key={key}>
                          {t(`categories.${key}`)}
                        </option>
                      ),
                    )}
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
                  <small className={styles.fieldHint}>
                    {t("create.messageHint", { count: message.length })}
                  </small>
                </label>
              </div>

              <label className={styles.filePicker}>
                <span>
                  <Paperclip size={15} /> {t("create.attachments")}
                </span>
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
                  {attachmentNames.map((name) => (
                    <span key={name}>
                      <Paperclip size={12} />
                      {name}
                    </span>
                  ))}
                </div>
              )}

              {formError && (
                <p className={styles.fieldError} role="alert">
                  {formError}
                </p>
              )}
              {fileError && (
                <p className={styles.fieldError} role="alert">
                  {fileError}
                </p>
              )}

              <div className={styles.buttonRow}>
                <button type="submit" className={styles.primaryButton}>
                  {t("create.prepare")}
                  <Send size={15} />
                </button>
                <button
                  type="button"
                  className={styles.secondaryButton}
                  onClick={() => setIsCreating(false)}
                >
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
                      {ticketMessage.attachmentNames.map((name) => (
                        <span key={name}>
                          <Paperclip size={12} />
                          {name}
                        </span>
                      ))}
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
                <span>
                  <Paperclip size={15} /> {t("replyAttachment")}
                </span>
                <input
                  type="file"
                  accept=".png,.jpg,.jpeg,.pdf"
                  multiple
                  onChange={(event) => readAttachmentNames(event, "reply")}
                />
              </label>
              {replyAttachmentNames.length > 0 && (
                <div className={styles.attachmentNames}>
                  {replyAttachmentNames.map((name) => (
                    <span key={name}>
                      <Paperclip size={12} />
                      {name}
                    </span>
                  ))}
                </div>
              )}
              {fileError && (
                <p className={styles.fieldError} role="alert">
                  {fileError}
                </p>
              )}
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
            <button
              type="button"
              className={styles.secondaryButton}
              onClick={() => setIsCreating(true)}
            >
              <Plus size={15} />
              {t("newTicket")}
            </button>
          </div>
        )}
      </section>
    </>
  );
}
