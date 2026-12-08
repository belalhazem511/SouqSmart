"use client";

import { useState, type FormEvent } from "react";
import {
  ArrowLeft,
  ArrowRight,
  Eye,
  EyeOff,
  House,
  ShieldCheck,
} from "lucide-react";
import { useLocale, useTranslations } from "next-intl";
import { Link, useRouter } from "@/i18n/navigation";
import { useCustomerServices } from "../state/CustomerServicesProvider";
import styles from "../customer-services.module.css";

export type AuthPageVariant = "login" | "register" | "verify" | "forgot" | "reset";

type NoticeKind = "info" | "success" | "warning";

export function AuthPage({ variant }: { variant: AuthPageVariant }) {
  const t = useTranslations("Auth");
  const router = useRouter();
  const { authDraft, setAuthDraft } = useCustomerServices();
  const locale = useLocale();
  const [fullName, setFullName] = useState(authDraft?.fullName ?? "");
  const [email, setEmail] = useState(authDraft?.email ?? "");
  const [customerType, setCustomerType] = useState<"individual" | "business">(
    authDraft?.customerType ?? "individual",
  );
  const [companyName, setCompanyName] = useState("");
  const [password, setPassword] = useState("");
  const [confirmPassword, setConfirmPassword] = useState("");
  const [verificationCode, setVerificationCode] = useState("");
  const [showPassword, setShowPassword] = useState(false);
  const [notice, setNotice] = useState<{ kind: NoticeKind; message: string } | null>(null);
  const [resetPreviewReady, setResetPreviewReady] = useState(false);

  const isRtl = locale === "ar";
  const BackIcon = isRtl ? ArrowRight : ArrowLeft;
  const ForwardIcon = isRtl ? ArrowLeft : ArrowRight;

  function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    setNotice(null);

    if (variant === "login") {
      setNotice({ kind: "warning", message: t("login.previewOnly") });
      return;
    }

    if (variant === "register") {
      if (password !== confirmPassword) {
        setNotice({ kind: "info", message: t("register.passwordMismatch") });
        return;
      }

      setAuthDraft({
        email: email.trim(),
        fullName: fullName.trim(),
        customerType,
        flow: "verification",
      });
      router.push("/auth/verify");
      return;
    }

    if (variant === "verify") {
      setNotice({ kind: "warning", message: t("verify.previewOnly") });
      return;
    }

    if (variant === "forgot") {
      setAuthDraft({
        email: email.trim(),
        fullName: "",
        customerType: "individual",
        flow: "passwordReset",
      });
      setResetPreviewReady(true);
      setNotice({ kind: "info", message: t("forgot.previewOnly") });
      return;
    }

    if (password !== confirmPassword) {
      setNotice({ kind: "info", message: t("reset.passwordMismatch") });
      return;
    }

    setNotice({ kind: "warning", message: t("reset.previewOnly") });
  }

  function handleGooglePreview() {
    setNotice({ kind: "info", message: t("common.googlePreview") });
  }

  const title = t(`${variant}.title`);
  const description = t(`${variant}.description`);
  const submitLabel = t(`${variant}.submit`);

  return (
    <main className={styles.page}>
      <section className={styles.authShell} aria-labelledby="auth-title">
        <aside className={styles.authStory}>
          <Link href="/" className={styles.authStoryBrand}>
            <House size={22} strokeWidth={2.2} />
            <span>Souq<span className={styles.authStoryBrandAccent}>Smart</span></span>
          </Link>

          <div className={styles.authStoryCopy}>
            <span>{t("story.eyebrow")}</span>
            <h2>{t("story.title")}</h2>
            <p>{t("story.description")}</p>
          </div>

          <div className={styles.authStoryFoot}>
            <ShieldCheck size={17} />
            <span>{t("story.footer")}</span>
          </div>
        </aside>

        <div className={styles.authPanel}>
          <div className={styles.authFormWrap}>
            <div className={styles.authHeading}>
              <span className={styles.eyebrow}>{t(`${variant}.eyebrow`)}</span>
              <h1 id="auth-title">{title}</h1>
              <p>{description}</p>
            </div>

            <div className={styles.previewBanner}>
              <ShieldCheck size={17} />
              <span>{t("common.previewNotice")}</span>
            </div>

            <form className={styles.authForm} onSubmit={handleSubmit}>
              {variant === "register" && (
                <>
                  <label className={styles.field}>
                    <span>{t("common.fullName")}</span>
                    <input
                      autoComplete="name"
                      required
                      value={fullName}
                      onChange={(event) => setFullName(event.target.value)}
                    />
                  </label>

                  <label className={styles.field}>
                    <span>{t("register.customerType")}</span>
                    <select
                      value={customerType}
                      onChange={(event) =>
                        setCustomerType(event.target.value as "individual" | "business")
                      }
                    >
                      <option value="individual">{t("register.individual")}</option>
                      <option value="business">{t("register.business")}</option>
                    </select>
                  </label>

                  {customerType === "business" && (
                    <label className={styles.field}>
                      <span>{t("register.companyName")}</span>
                      <input
                        required
                        value={companyName}
                        onChange={(event) => setCompanyName(event.target.value)}
                      />
                    </label>
                  )}
                </>
              )}

              {(variant === "login" ||
                variant === "register" ||
                variant === "verify" ||
                variant === "forgot" ||
                variant === "reset") && (
                <label className={styles.field}>
                  <span>{t("common.email")}</span>
                  <input
                    type="email"
                    autoComplete="email"
                    required
                    value={email}
                    onChange={(event) => setEmail(event.target.value)}
                    placeholder="name@example.com"
                  />
                </label>
              )}

              {variant === "verify" && (
                <label className={styles.field}>
                  <span>{t("verify.code")}</span>
                  <input
                    inputMode="numeric"
                    autoComplete="one-time-code"
                    pattern="[0-9]{6}"
                    maxLength={6}
                    required
                    value={verificationCode}
                    onChange={(event) =>
                      setVerificationCode(event.target.value.replace(/\D/g, "").slice(0, 6))
                    }
                    placeholder="000000"
                  />
                  <small className={styles.fieldHint}>{t("verify.codeHint")}</small>
                </label>
              )}

              {(variant === "login" || variant === "register" || variant === "reset") && (
                <>
                  <label className={styles.field}>
                    <span>{t("common.password")}</span>
                    <span className={styles.passwordWrap}>
                      <input
                        type={showPassword ? "text" : "password"}
                        autoComplete={
                          variant === "login"
                            ? "current-password"
                            : "new-password"
                        }
                        required
                        value={password}
                        onChange={(event) => setPassword(event.target.value)}
                      />
                      <button
                        type="button"
                        className={styles.passwordToggle}
                        onClick={() => setShowPassword((current) => !current)}
                        aria-label={showPassword ? t("common.hidePassword") : t("common.showPassword")}
                        aria-pressed={showPassword}
                      >
                        {showPassword ? <EyeOff size={17} /> : <Eye size={17} />}
                      </button>
                    </span>
                  </label>

                  {(variant === "register" || variant === "reset") && (
                    <label className={styles.field}>
                      <span>{t("common.confirmPassword")}</span>
                      <input
                        type={showPassword ? "text" : "password"}
                        autoComplete="new-password"
                        required
                        value={confirmPassword}
                        onChange={(event) => setConfirmPassword(event.target.value)}
                      />
                    </label>
                  )}
                </>
              )}

              {notice && (
                <div
                  className={`${styles.notice} ${
                    notice.kind === "success"
                      ? styles.noticeSuccess
                      : notice.kind === "warning"
                        ? styles.noticeWarning
                        : ""
                  }`}
                  role="status"
                >
                  <ShieldCheck size={17} />
                  <span>{notice.message}</span>
                </div>
              )}

              <button type="submit" className={styles.primaryButton}>
                {submitLabel}
                <ForwardIcon size={16} />
              </button>

              {(variant === "login" || variant === "register") && (
                <>
                  <div className={styles.authSeparator}>{t("common.or")}</div>
                  <button
                    type="button"
                    className={styles.secondaryButton}
                    onClick={handleGooglePreview}
                  >
                    <span aria-hidden="true">G</span>
                    {t("common.google")}
                  </button>
                </>
              )}
            </form>

            {variant === "login" && (
              <div className={styles.authFoot}>
                <Link href="/auth/forgot-password" className={styles.textLink}>
                  {t("login.forgot")}
                </Link>
                <span>{t("login.noAccount")} <Link href="/auth/register" className={styles.textLink}>{t("login.registerLink")}</Link></span>
              </div>
            )}

            {variant === "register" && (
              <div className={styles.authFoot}>
                <span>{t("register.haveAccount")}</span>
                <Link href="/auth/login" className={styles.textLink}>{t("register.loginLink")}</Link>
              </div>
            )}

            {variant === "verify" && (
              <div className={styles.authFoot}>
                <Link href="/auth/register" className={styles.textLink}>{t("verify.backToRegister")}</Link>
                <Link href="/auth/login" className={styles.textLink}>{t("verify.backToLogin")}</Link>
              </div>
            )}

            {variant === "forgot" && (
              <div className={styles.authFoot}>
                <Link href="/auth/login" className={styles.textLink}>{t("common.backToLogin")}</Link>
                {resetPreviewReady && (
                  <Link href="/auth/reset-password" className={styles.textLink}>
                    {t("forgot.openResetPreview")}
                  </Link>
                )}
              </div>
            )}

            {variant === "reset" && (
              <div className={styles.authFoot}>
                <Link href="/auth/login" className={styles.textLink}>{t("common.backToLogin")}</Link>
                <span>{t("reset.emailLabel", { email: authDraft?.email || email || t("common.notProvided") })}</span>
              </div>
            )}

            <Link href="/" className={styles.textLink}>
              <BackIcon size={15} />
              {t("common.backToStore")}
            </Link>
          </div>
        </div>
      </section>
    </main>
  );
}
