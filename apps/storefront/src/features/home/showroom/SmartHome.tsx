"use client";
import { useState } from "react";
import { Lightbulb, Blinds, LockKeyhole, LockKeyholeOpen, ArrowUpRight } from "lucide-react";
import { useTranslations } from "next-intl";
import { Link } from "@/i18n/navigation";
import { initialSettings, type HomeSettings } from "./settings";
import { Viewer } from "./Viewer";
import s from "./showroom.module.css";

const controls = [
  { key: "light", Icon: Lightbulb, slug: "rgb-smart-bulb-10w", states: ["off", "on"] },
  { key: "curtains", Icon: Blinds, slug: "smart-curtain-motor", states: ["open", "closed"] },
  { key: "entry", Icon: LockKeyhole, slug: "smart-door-lock", states: ["locked", "unlocked"] },
] as const;

export function SmartHome() {
  const t = useTranslations("Home.demo");
  const [settings, setSettings] = useState<HomeSettings>(initialSettings);
  const [selected, setSelected] = useState<keyof HomeSettings>("light");
  const current = controls.find((item) => item.key === selected)!;
  return (
    <div className={s.stage} data-lit={settings.light}>
      <Viewer settings={settings} poster="/images/home/reference/villa.webp" />
      <div className={s.controls} role="group" aria-label={t("try")}>
        {controls.map(({ key, Icon, states }) => {
          const Symbol = key === "entry" && settings.entry ? LockKeyholeOpen : Icon;
          return (
            <button
              type="button"
              key={key}
              data-device={key}
              aria-pressed={settings[key]}
              data-active={selected === key}
              onClick={() => {
                setSelected(key);
                setSettings((prev) => ({ ...prev, [key]: !prev[key] }));
              }}
            >
              <Symbol size={19} />
              <span>
                {t(key)}
                <small>{t(states[Number(settings[key])])}</small>
              </span>
            </button>
          );
        })}
      </div>
      <Link key={selected} href={`/products/${current.slug}`} className={s.shop}>
        {t(`shop.${selected}`)} <ArrowUpRight size={15} />
      </Link>
    </div>
  );
}
