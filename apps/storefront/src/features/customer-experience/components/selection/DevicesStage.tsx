"use client";

import { useState } from "react";
import Image from "@/components/media/DemoImage";
import { useTranslations } from "next-intl";
import { BedDouble, ChefHat, DoorOpen, Info, Network, Plus, Sofa, Utensils } from "lucide-react";
import type { RoomEntry } from "../QuotationSetupSteps";
import styles from "../quotation-selection.module.css";

import { MAX_ROOMS } from "../../utils/preview-validation";

import { type Shared, Progress, Actions, Heading, Breadcrumb, Counter } from "./StageControls";
import {
  type DevicePlan,
  type DeviceNeed,
  type Kind,
  kinds,
  emptyNeed,
  deviceImages,
  summarizeNeeds,
} from "./devicePlan";
export function DevicesStage({
  rooms,
  onRooms,
  plan,
  onPlan,
  extraProducts,
  ...nav
}: Shared & {
  rooms: RoomEntry[];
  onRooms: (rooms: RoomEntry[]) => void;
  plan: DevicePlan;
  onPlan: (p: DevicePlan) => void;
  extraProducts: number;
}) {
  const l = useTranslations("Quotation.layout");
  const t = useTranslations("Quotation.selection");
  const [active, setActive] = useState<number | null>(null);
  const room = rooms.find((r) => r.id === active) ?? rooms[0];
  const rows = summarizeNeeds(rooms, plan);
  const circuits = rows.reduce((n, r) => n + r.circuits, 0);
  const patch = (kind: Kind, change: Partial<DeviceNeed>) => {
    if (room)
      onPlan({
        ...plan,
        [room.id]: {
          ...plan[room.id],
          [kind]: { ...emptyNeed, ...plan[room.id]?.[kind], ...change },
        },
      });
  };
  const addRoom = () => {
    if (rooms.length >= MAX_ROOMS) return;
    const id = Math.max(0, ...rooms.map((r) => r.id), ...Object.keys(plan).map(Number)) + 1;
    onRooms([
      ...rooms,
      {
        id,
        name: l("roomDefault", { number: rooms.length + 1 }),
        quantity: 1,
        area: "",
        notes: "",
      },
    ]);
    setActive(id);
  };
  return (
    <div className={`${styles.stage} ${styles.devices}`}>
      <Breadcrumb />
      <Heading
        title={t("devicesTitle")}
        hint={t("devicesHint")}
        pageLabel={t("pageLabel", { number: 14 })}
      />
      <Progress
        current={0}
        onJump={nav.onJump}
        items={[
          { label: t("devices"), step: 2 },
          { label: t("brandsModels"), step: 4 },
          { label: t("quoteDetails"), step: 5 },
          { label: t("reviewSubmit"), step: 6 },
        ]}
      />
      <section className={styles.roomSection}>
        <h2>{t("selectRooms")}</h2>
        <p>{t("selectRoomsHint")}</p>
        <div className={styles.roomTabs}>
          {rooms.map((r, index) => {
            const Icon = [Sofa, BedDouble, BedDouble, ChefHat, Utensils, DoorOpen][index % 6];
            const count = kinds.filter(
              (k) => (plan[r.id]?.[k]?.quantity ?? 0) > 0 || plan[r.id]?.[k]?.unsure,
            ).length;
            return (
              <button
                key={r.id}
                type="button"
                data-active={room?.id === r.id}
                aria-pressed={room?.id === r.id}
                onClick={() => setActive(r.id)}
              >
                <Icon size={23} />
                <span>
                  {r.name}
                  {count ? ` (${count})` : ""}
                </span>
              </button>
            );
          })}
          <button
            className={styles.addRoom}
            type="button"
            disabled={rooms.length >= MAX_ROOMS}
            onClick={addRoom}
          >
            <Plus size={21} />
            {l("addRoom")}
          </button>
        </div>
      </section>
      <div className={styles.deviceLayout}>
        <section className={styles.panel}>
          <h2>{t("chooseDevices")}</h2>
          <p>{room ? t("chooseDevicesHint", { room: room.name }) : t("noRooms")}</p>
          {room && (
            <div className={styles.deviceRows}>
              {kinds.map((kind) => {
                const need = plan[room.id]?.[kind] ?? emptyNeed;
                return (
                  <div className={styles.deviceRow} key={kind} data-switch={kind === "switches"}>
                    <Image src={deviceImages[kind]} width={116} height={82} alt="" />
                    <div className={styles.deviceCopy}>
                      <strong>{t(`kind.${kind}.title`)}</strong>
                      <small>{t(`kind.${kind}.description`)}</small>
                    </div>
                    <div className={styles.controls}>
                      {kind === "switches" && (
                        <div>
                          <strong>{t("gang")}</strong>
                          <div className={styles.gangGroup}>
                            {[1, 2, 3].map((g) => (
                              <button
                                type="button"
                                key={g}
                                aria-pressed={need.gang === g}
                                data-active={need.gang === g}
                                onClick={() => patch(kind, { gang: g })}
                              >
                                {t("gangValue", { count: g })}
                                <small>{t("circuitCount", { count: g })}</small>
                              </button>
                            ))}
                          </div>
                        </div>
                      )}
                      <div>
                        <strong>{l("quantity")}</strong>
                        <Counter
                          label={t(`kind.${kind}.title`)}
                          value={need.quantity}
                          onChange={(quantity) => patch(kind, { quantity })}
                        />
                      </div>
                      {kind === "switches" && (
                        <div className={styles.circuitHint}>
                          <Info size={14} />
                          {t("circuitFormula", {
                            quantity: need.quantity,
                            gang: need.gang,
                            total: need.quantity * need.gang,
                          })}
                        </div>
                      )}
                    </div>
                    <label className={styles.unsure}>
                      <input
                        type="checkbox"
                        checked={need.unsure}
                        onChange={(e) => patch(kind, { unsure: e.target.checked })}
                      />
                      {t("notSure")}
                    </label>
                  </div>
                );
              })}
            </div>
          )}
        </section>
        <aside className={styles.panel}>
          <h2>{t("summary")}</h2>
          <p>{t("devicesSummaryHint")}</p>
          <div className={styles.summaryRows}>
            {rows
              .filter((r) => r.quantity || r.unsure)
              .map((r) => (
                <div key={r.kind} className={styles.summaryRow}>
                  <Image src={deviceImages[r.kind]} width={32} height={32} alt="" />
                  <div>
                    <strong>{t(`kind.${r.kind}.title`)}</strong>
                    <small>
                      {l("quantity")}: {r.quantity}
                      {r.unsure ? ` · ${t("notSure")}` : ""}
                    </small>
                  </div>
                  <b>{r.kind === "switches" ? t("circuitCount", { count: r.circuits }) : "—"}</b>
                </div>
              ))}
            {!rows.some((r) => r.quantity || r.unsure) && <p>{t("noneDevices")}</p>}
            {extraProducts > 0 && <p>{t("catalogRefs", { count: extraProducts })}</p>}
          </div>
          <div className={styles.summaryHighlight}>
            <Network size={25} />
            <strong>{t("totalCircuits")}</strong>
            <b>{circuits}</b>
          </div>
          <div className={styles.info}>
            <Info size={21} />
            <div>
              <strong>{t("circuitsTitle")}</strong>
              <p>{t("circuitsHint")}</p>
            </div>
          </div>
        </aside>
      </div>
      <div className={styles.deviceActions}>
        <Actions {...nav} />
      </div>
    </div>
  );
}
