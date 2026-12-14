"use client";

import type { RoomEntry } from "../QuotationSetupSteps";

export const kinds = ["switches", "curtains", "ac", "sensors"] as const;
export type Kind = (typeof kinds)[number];
export type DeviceNeed = { quantity: number; gang: number; unsure: boolean };
export type DevicePlan = Record<number, Partial<Record<Kind, DeviceNeed>>>;
export const emptyNeed: DeviceNeed = { quantity: 0, gang: 3, unsure: false };
export const deviceImages: Record<Kind, string> = {
  switches: "/images/home/products/switch.webp",
  curtains: "/images/products/smart-curtain-motor.svg",
  ac: "/images/quotation/ac-controller.webp",
  sensors: "/images/products/smart-motion-sensor.svg",
};
export function summarizeNeeds(rooms: RoomEntry[], plan: DevicePlan) {
  return kinds.map((kind) => {
    const rows = rooms.map((room) => ({
      need: plan[room.id]?.[kind] ?? emptyNeed,
      count: room.quantity,
    }));
    return {
      kind,
      quantity: rows.reduce((n, r) => n + r.need.quantity * r.count, 0),
      circuits:
        kind === "switches"
          ? rows.reduce((n, r) => n + r.need.quantity * r.need.gang * r.count, 0)
          : 0,
      unsure: rows.some((r) => r.need.unsure),
    };
  });
}
