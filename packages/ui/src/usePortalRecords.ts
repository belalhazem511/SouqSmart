"use client";

import { useState } from "react";
import { filterRecords, type PortalRecord } from "./records";

// Only the admin starts with the first record open.
export function usePortalRecords<T extends PortalRecord>(
  initialRecords: T[],
  query: string,
  selectFirst = false,
) {
  const [records, setRecords] = useState(() => [...initialRecords]);
  const [statusFilter, setStatusFilter] = useState("all");
  const [tableQuery, setTableQuery] = useState("");
  const [selectedId, setSelectedId] = useState<string | null>(
    selectFirst ? (initialRecords[0]?.id ?? null) : null,
  );
  const [toast, setToast] = useState("");
  const filteredRecords = filterRecords(records, query, tableQuery, statusFilter);
  const selectedRecord = filteredRecords.find((record) => record.id === selectedId) ?? null;
  const statusOptions = Array.from(new Set(records.map((record) => record.status)));

  return {
    records,
    setRecords,
    filteredRecords,
    selectedRecord,
    setSelectedId,
    statusFilter,
    setStatusFilter,
    statusOptions,
    tableQuery,
    setTableQuery,
    toast,
    setToast,
  };
}
