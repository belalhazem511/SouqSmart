"use client";
import { useEffect, useRef, useState } from "react";
import { RotateCcw, ChevronLeft, ChevronRight } from "lucide-react";
import { useTranslations } from "next-intl";
import Image from "next/image";
import type { createViewer } from "./renderer";
import type { HomeSettings } from "./settings";
import s from "./showroom.module.css";

type Props = { product?: string; poster: string; settings?: HomeSettings };
export function Viewer({ product, poster, settings }: Props) {
  const t = useTranslations("Home.demo");
  const ref = useRef<HTMLCanvasElement>(null);
  const viewer = useRef<ReturnType<typeof createViewer> | null>(null);
  const [failed, setFailed] = useState(false);
  const [active, setActive] = useState(false);
  const latest = useRef(settings);
  useEffect(() => {
    latest.current = settings;
    if (settings) viewer.current?.change(settings);
  }, [settings]);
  useEffect(() => {
    let cancelled = false;
    const canvas = ref.current!;
    function fail() {
      if (!cancelled) setFailed(true);
    }
    canvas.addEventListener("webglcontextlost", fail);
    import("./renderer")
      .then(({ createViewer }) => {
        if (cancelled) return;
        viewer.current = createViewer(canvas, product);
        if (latest.current) viewer.current.change(latest.current);
      })
      .catch(fail);
    return () => {
      cancelled = true;
      canvas.removeEventListener("webglcontextlost", fail);
      viewer.current?.dispose();
      viewer.current = null;
    };
  }, [product]);
  return (
    <div
      className={s.viewer}
      data-failed={failed}
      data-product={!!product}
      data-light={settings?.light}
    >
      <canvas ref={ref} aria-label={t(product ? "device" : "villa")} role="img" />
      <Image
        src={poster}
        alt=""
        fill
        priority={!product}
        sizes="(max-width:760px) 100vw, 54vw"
        className={s.poster}
      />
      {!failed && (
        <div className={s.orbit} dir="ltr">
          <button
            type="button"
            aria-label={t("left")}
            onClick={() => viewer.current?.rotate(-0.52)}
          >
            <ChevronLeft size={16} />
          </button>
          <button
            type="button"
            aria-label={t("reset")}
            title={t("reset")}
            onClick={() => viewer.current?.reset()}
          >
            <RotateCcw size={15} />
          </button>
          <button
            type="button"
            aria-label={t("right")}
            onClick={() => viewer.current?.rotate(0.52)}
          >
            <ChevronRight size={16} />
          </button>
        </div>
      )}
      {!failed && product && (
        <button
          className={s.action}
          type="button"
          aria-pressed={active}
          onClick={() => {
            viewer.current?.toggle();
            setActive(!active);
          }}
        >
          {t(`actions.${product}`)}
        </button>
      )}
      <span className={s.hint}>{t(failed ? "fallback" : "drag")}</span>
    </div>
  );
}
