"use client";
import { Panel, Button, Field } from "../AdminReferencePrimitives";
import s from "../../admin-reference.module.css";

import { type AdminWorkspaceModel } from "./useAdminWorkspace";
export function AccessSettings({ model }: { model: AdminWorkspaceModel }) {
  const { copy, t, setNotice, settings, setSettings, policyNotes, setPolicyNotes } = model;
  return (
    <>
      <Panel title={t("Settings", "الإعدادات")}>
        <div className={s.settingsGrid}>
          <Panel title={t("Operational Notification Channels", "قنوات الإشعارات")}>
            <div className={s.stack}>
              {[
                t("Email Notifications", "إشعارات البريد"),
                t("In-App Notifications", "إشعارات التطبيق"),
                t("SMS Alerts", "رسائل نصية"),
                t("Webhooks", "ويب هوك"),
              ].map((x, i) => (
                <label key={x} className={s.switchRow}>
                  {x}
                  <input
                    type="checkbox"
                    checked={settings[i]}
                    onChange={(e) =>
                      setSettings((old) => old.map((v, j) => (i === j ? e.target.checked : v)))
                    }
                  />
                </label>
              ))}
            </div>
          </Panel>
          <Panel title={t("Published Policy Links", "روابط السياسات")}>
            <Field label={t("Policy notes (preview)", "ملاحظات السياسات")}>
              <textarea
                rows={4}
                value={policyNotes}
                onChange={(e) => setPolicyNotes(e.target.value)}
              />
            </Field>
          </Panel>
          <Panel title={t("Enabled Payment Methods", "طرق الدفع")}>
            <p className={s.muted}>
              {t(
                "Payment configuration is unavailable until the API is connected.",
                "إعداد الدفع غير متاح حتى ربط الخادم.",
              )}
            </p>
          </Panel>
        </div>
        <div className={s.editorFooter}>
          <Button
            primary
            onClick={() =>
              setNotice(
                t("Settings draft saved for this session.", "تم حفظ مسودة الإعدادات لهذه الجلسة."),
              )
            }
          >
            {copy.common.save}
          </Button>
        </div>
      </Panel>
    </>
  );
}
