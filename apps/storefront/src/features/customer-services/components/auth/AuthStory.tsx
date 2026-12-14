"use client";

import { ShieldCheck, Truck, Headphones } from "lucide-react";
import styles from "../auth-reference.module.css";

import { type AuthFormModel } from "./useAuthForm";
export function AuthStory({ model }: { model: AuthFormModel }) {
  const { variant, t, lit, setLit, locale, isRegistration } = model;
  return (
    <>
      <aside className={styles.story}>
        <div className={styles.storyCopy}>
          <h2>
            {t(
              variant === "login"
                ? "story.loginTitle"
                : isRegistration
                  ? "story.registerTitle"
                  : "reset.title",
            )}
          </h2>
          <p>
            {t(
              variant === "login"
                ? "story.loginDescription"
                : isRegistration
                  ? "story.registerDescription"
                  : "reset.description",
            )}
          </p>
        </div>
        <div className={styles.art} data-lit={lit}>
          <button type="button" aria-pressed={lit} onClick={() => setLit(!lit)}>
            {locale === "ar"
              ? lit
                ? "إطفاء الإضاءة"
                : "تشغيل الإضاءة"
              : lit
                ? "Lights off"
                : "Lights on"}
          </button>
        </div>
        {isRegistration && (
          <div className={styles.benefits}>
            {[ShieldCheck, Truck, Headphones].map((Icon, i) => (
              <div key={i}>
                <span>
                  <Icon size={29} />
                </span>
                <div>
                  <strong>{t(`reference.benefit${i}Title`)}</strong>
                  <p>{t(`reference.benefit${i}Text`)}</p>
                </div>
              </div>
            ))}
          </div>
        )}
      </aside>
    </>
  );
}
