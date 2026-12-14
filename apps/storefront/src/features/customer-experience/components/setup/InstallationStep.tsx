"use client";

import { useState } from "react";
import { Package, Trash2, UploadCloud, Wrench } from "lucide-react";
import { useTranslations } from "next-intl";
import { selectPlans } from "../../utils/preview-validation";
import styles from "../quotation-setup.module.css";

import { FieldTitle, type InstallationSetup } from "./fields";
export function InstallationStep({
  scope,
  setScope,
  value,
  onChange,
}: {
  scope: string;
  setScope: (scope: string) => void;
  value: InstallationSetup;
  onChange: (value: InstallationSetup) => void;
}) {
  const l = useTranslations("Quotation.layout");
  const [error, setError] = useState(false);
  const patch = (change: Partial<InstallationSetup>) => onChange({ ...value, ...change });
  function addFiles(files: File[]) {
    const result = selectPlans(value.files, files);
    setError(result.rejected);
    patch({ files: result.files });
  }
  return (
    <div className={styles.installContent}>
      <section className={styles.panel}>
        <FieldTitle title={l("scope") + " *"} hint={l("scopeHint")} />
        <div className={styles.twoColumns}>
          {(
            [
              { key: "notRequired", title: "supply", desc: "supplyDesc", Icon: Package },
              { key: "required", title: "install", desc: "installDesc", Icon: Wrench },
            ] as const
          ).map(({ key, title, desc, Icon }) => (
            <label key={key} className={styles.option} data-selected={scope === key}>
              <input
                type="radio"
                name="scope"
                checked={scope === key}
                onChange={() => setScope(key)}
              />
              <Icon size={32} />
              <span>
                <strong>{l(title)}</strong>
                <small>{l(desc)}</small>
              </span>
            </label>
          ))}
        </div>
      </section>
      <div className={styles.twoColumns}>
        <section className={styles.panel}>
          <FieldTitle title={l("neutral") + " *"} hint={l("neutralHint")} />
          <div className={styles.finishCards}>
            {(["yes", "no", "unsure"] as const).map((neutral) => (
              <label
                key={neutral}
                className={styles.option}
                data-selected={value.neutral === neutral}
              >
                <input
                  type="radio"
                  name="neutral"
                  checked={value.neutral === neutral}
                  onChange={() => patch({ neutral })}
                />
                <span>{l(neutral)}</span>
              </label>
            ))}
          </div>
        </section>
        <section className={styles.panel}>
          <label className={styles.field}>
            <FieldTitle title={l("existing")} hint={l("existingHint")} />
            <textarea
              rows={2}
              value={value.existing}
              maxLength={1000}
              onChange={(e) => patch({ existing: e.target.value })}
            />
          </label>
        </section>
        <section className={styles.panel}>
          <FieldTitle title={l("plans")} hint={l("plansHint")} />
          <label
            className={styles.upload}
            onDragOver={(e) => e.preventDefault()}
            onDrop={(e) => {
              e.preventDefault();
              addFiles(Array.from(e.dataTransfer.files));
            }}
          >
            <UploadCloud size={26} />
            <strong>{l("upload")}</strong>
            <small>{l("uploadHint")}</small>
            <input
              type="file"
              multiple
              accept=".pdf,.dwg,.jpg,.jpeg,.png"
              onChange={(e) => {
                addFiles(Array.from(e.target.files ?? []));
                e.target.value = "";
              }}
            />
          </label>
          {error && (
            <p role="alert" className={styles.danger}>
              {l("fileError")}
            </p>
          )}
          {value.files.map((file, index) => (
            <div className={styles.fileRow} key={`${file.name}-${index}`}>
              <span>{file.name}</span>
              <button
                type="button"
                aria-label={l("removeFile")}
                onClick={() => patch({ files: value.files.filter((_, i) => i !== index) })}
              >
                <Trash2 size={15} />
              </button>
            </div>
          ))}
        </section>
        <section className={styles.panel}>
          <label className={styles.field}>
            <FieldTitle title={l("additional")} hint={l("additionalHint")} />
            <textarea
              rows={5}
              value={value.notes}
              maxLength={2000}
              onChange={(e) => patch({ notes: e.target.value })}
            />
          </label>
        </section>
      </div>
    </div>
  );
}
