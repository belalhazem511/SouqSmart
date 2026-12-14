"use client";

import { useMemo, useState, type FormEvent, type ChangeEvent } from "react";
import { useLocale, useTranslations } from "next-intl";
import { useCustomerServices } from "../../state/CustomerServicesProvider";
import type { SupportTicket } from "../../state/customer-services.types";
import styles from "../../customer-services.module.css";

const allowedFileTypes: Record<string, string> = {
  ".png": "image/png",
  ".jpg": "image/jpeg",
  ".jpeg": "image/jpeg",
  ".pdf": "application/pdf",
};
const maximumFileSize = 5 * 1024 * 1024;
export const maximumFiles = 5;

export function formatDate(value: string, locale: string) {
  return new Date(value).toLocaleString(locale === "ar" ? "ar-EG" : "en-EG", {
    dateStyle: "medium",
    timeStyle: "short",
  });
}

export function useSupportCenter() {
  const t = useTranslations("Support");
  const locale = useLocale();
  const { tickets, createTicket, replyToTicket } = useCustomerServices();
  const [selectedTicketId, setSelectedTicketId] = useState<string | null>(null);
  const [isCreating, setIsCreating] = useState(() => tickets.length === 0);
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
    if (target === "new") setAttachmentNames([]);
    else setReplyAttachmentNames([]);

    if (files.length > maximumFiles) {
      setFileError(t("validation.tooManyFiles"));
      event.target.value = "";
      return;
    }

    const invalidFile = files.find((file) => {
      const extension = file.name.slice(file.name.lastIndexOf(".")).toLowerCase();
      return (
        file.size <= 0 ||
        file.size > maximumFileSize ||
        !allowedFileTypes[extension] ||
        (!!file.type && file.type !== allowedFileTypes[extension])
      );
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

    if (fileError) return;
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
    if (!selectedTicketId || !reply.trim() || fileError || selectedTicket?.status === "resolved")
      return;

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

  return {
    t,
    locale,
    tickets,
    selectedTicketId,
    setSelectedTicketId,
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
    setFileError,
    formError,
    setFormError,
    replyNotice,
    setReplyNotice,
    selectedTicket,
    readAttachmentNames,
    handleCreateTicket,
    handleReply,
    statusClass,
  };
}
export type SupportCenterModel = ReturnType<typeof useSupportCenter>;
