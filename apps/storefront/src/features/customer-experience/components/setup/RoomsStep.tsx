"use client";

import { useRef } from "react";
import { Copy, Minus, Plus, Trash2 } from "lucide-react";
import { useTranslations } from "next-intl";
import { MAX_ROOMS } from "../../utils/preview-validation";
import styles from "../quotation-setup.module.css";

import { type RoomEntry } from "./fields";
export function RoomsStep({
  rooms,
  onChange,
}: {
  rooms: RoomEntry[];
  onChange: (rooms: RoomEntry[]) => void;
}) {
  const l = useTranslations("Quotation.layout");
  const t = useTranslations("Quotation");
  const nextId = useRef(Math.max(0, ...rooms.map((r) => r.id)) + 1);
  const patch = (id: number, change: Partial<RoomEntry>) =>
    onChange(rooms.map((r) => (r.id === id ? { ...r, ...change } : r)));
  const copy = (room: RoomEntry) => ({ ...room, id: nextId.current++ });
  return (
    <div className={styles.roomsContent}>
      <div className={styles.roomToolbar}>
        <h3>{l("roomsTitle", { count: rooms.length })}</h3>
        <div className={styles.roomActions}>
          <button
            type="button"
            disabled={rooms.length >= MAX_ROOMS}
            onClick={() =>
              onChange([
                ...rooms,
                {
                  id: nextId.current++,
                  name: l("roomDefault", { number: rooms.length + 1 }),
                  quantity: 1,
                  area: "",
                  notes: "",
                },
              ])
            }
          >
            <Plus size={16} />
            {l("addRoom")}
          </button>
          <button
            type="button"
            disabled={!rooms.length || rooms.length * 2 > MAX_ROOMS}
            onClick={() => onChange([...rooms, ...rooms.map(copy)])}
          >
            <Copy size={15} />
            {l("duplicateAll")}
          </button>
          <button
            type="button"
            className={styles.danger}
            disabled={!rooms.length}
            onClick={() => onChange([])}
          >
            <Trash2 size={15} />
            {l("clearAll")}
          </button>
        </div>
      </div>
      <div className={styles.tableWrap}>
        <table className={styles.roomsTable}>
          <thead>
            <tr>
              <th>#</th>
              <th>{l("roomName")} *</th>
              <th>{l("quantity")} *</th>
              <th>{l("roomArea")}</th>
              <th>{l("notes")}</th>
              <th>{l("actions")}</th>
            </tr>
          </thead>
          <tbody>
            {rooms.map((room, index) => (
              <tr key={room.id}>
                <td>
                  <span className={styles.rowNumber}>{index + 1}</span>
                </td>
                <td>
                  <input
                    aria-label={`${l("roomName")} ${index + 1}`}
                    value={room.name}
                    maxLength={100}
                    onChange={(e) => patch(room.id, { name: e.target.value })}
                  />
                </td>
                <td>
                  <div className={styles.quantity}>
                    <button
                      type="button"
                      aria-label={t("decreaseRoom")}
                      disabled={room.quantity <= 1}
                      onClick={() => patch(room.id, { quantity: room.quantity - 1 })}
                    >
                      <Minus size={15} />
                    </button>
                    <output>{room.quantity}</output>
                    <button
                      type="button"
                      aria-label={t("increaseRoom")}
                      disabled={room.quantity >= 20}
                      onClick={() => patch(room.id, { quantity: room.quantity + 1 })}
                    >
                      <Plus size={15} />
                    </button>
                  </div>
                </td>
                <td>
                  <input
                    type="number"
                    min={0}
                    max={100000}
                    aria-label={`${l("roomArea")} ${index + 1}`}
                    value={room.area}
                    onChange={(e) => patch(room.id, { area: e.target.value })}
                  />
                </td>
                <td>
                  <input
                    aria-label={`${l("notes")} ${index + 1}`}
                    value={room.notes}
                    maxLength={500}
                    onChange={(e) => patch(room.id, { notes: e.target.value })}
                  />
                </td>
                <td>
                  <div className={styles.rowActions}>
                    <button
                      type="button"
                      aria-label={l("duplicate")}
                      disabled={rooms.length >= MAX_ROOMS}
                      onClick={() => onChange([...rooms, copy(room)])}
                    >
                      <Copy size={17} />
                    </button>
                    <button
                      type="button"
                      aria-label={l("deleteRoom")}
                      className={styles.danger}
                      onClick={() => onChange(rooms.filter((r) => r.id !== room.id))}
                    >
                      <Trash2 size={17} />
                    </button>
                  </div>
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
    </div>
  );
}
