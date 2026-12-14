"use client";

import { type ReactNode } from "react";
import { Eye, EyeOff, Mail, LockKeyhole, UserRound, CheckCircle2 } from "lucide-react";
import { Link } from "@/i18n/navigation";
import styles from "./auth-reference.module.css";

import { useAuthForm } from "./auth/useAuthForm";
import { AuthStory } from "./auth/AuthStory";
import { type AuthPageVariant } from "./auth/useAuthForm";
export type { AuthPageVariant };
export function AuthPage({ variant }: { variant: AuthPageVariant }) {
  const model = useAuthForm({ variant });
  const {
    t,
    fullName,
    setFullName,
    email,
    setEmail,
    customerType,
    setCustomerType,
    companyName,
    setCompanyName,
    password,
    setPassword,
    confirmation,
    setConfirmation,
    code,
    setCode,
    showPassword,
    setShowPassword,
    showConfirmation,
    setShowConfirmation,
    remember,
    setRemember,
    consent,
    setConsent,
    notice,
    setNotice,
    resetReady,
    Back,
    isRegistration,
    isReset,
    hasPassword,
    rules,
    submit,
  } = model;
  function field(label: string, icon: ReactNode, input: ReactNode, action?: ReactNode) {
    return (
      <label className={styles.field}>
        <span>{label}</span>
        <span className={styles.inputBox}>
          {icon}
          {input}
          {action}
        </span>
      </label>
    );
  }
  function passwordField(confirm = false) {
    const visible = confirm ? showConfirmation : showPassword;
    const setVisible = confirm ? setShowConfirmation : setShowPassword;
    return field(
      t(confirm ? "common.confirmPassword" : isReset ? "reference.newPassword" : "common.password"),
      <LockKeyhole size={20} />,
      <input
        type={visible ? "text" : "password"}
        autoComplete={variant === "login" ? "current-password" : "new-password"}
        required
        maxLength={256}
        value={confirm ? confirmation : password}
        onChange={(e) => (confirm ? setConfirmation : setPassword)(e.target.value)}
        placeholder={t(
          confirm
            ? "reference.confirmPlaceholder"
            : isRegistration
              ? "reference.createPassword"
              : "reference.passwordPlaceholder",
        )}
      />,
      <button
        type="button"
        className={styles.passwordToggle}
        aria-label={t(visible ? "common.hidePassword" : "common.showPassword")}
        aria-pressed={visible}
        onClick={() => setVisible(!visible)}
      >
        {visible ? <EyeOff size={18} /> : <Eye size={18} />}{" "}
        {variant === "login" && <span>{t(visible ? "reference.hide" : "reference.show")}</span>}
      </button>,
    );
  }
  const backLink = (
    <Link href="/auth/login" className={styles.backLink}>
      <Back size={17} />
      {t("common.backToLogin")}
    </Link>
  );
  return (
    <main className={styles.page} data-auth-screen={variant}>
      <section className={styles.shell} data-variant={variant} aria-labelledby="auth-title">
        {(variant === "login" || isRegistration || isReset) && <AuthStory model={model} />}
        <div className={styles.panel}>
          <div className={styles.formWrap}>
            {!isReset && (
              <header className={styles.heading}>
                {variant === "verify" && (
                  <span className={styles.verifyIcon}>
                    <Mail size={54} />
                  </span>
                )}
                <h1 id="auth-title">{t(`${variant}.title`)}</h1>
                <p>
                  {variant === "verify" && email
                    ? t("reference.verifyDraft", { email })
                    : t(`${variant}.description`)}
                </p>
              </header>
            )}
            {isReset && (
              <h1 id="auth-title" className={styles.srOnly}>
                {t("reset.title")}
              </h1>
            )}
            <form className={styles.form} onSubmit={submit}>
              {isRegistration &&
                field(
                  t("common.fullName"),
                  <UserRound size={21} />,
                  <input
                    autoComplete="name"
                    required
                    maxLength={120}
                    value={fullName}
                    onChange={(e) => setFullName(e.target.value)}
                    placeholder={t("reference.namePlaceholder")}
                  />,
                )}
              {!isReset &&
                variant !== "verify" &&
                field(
                  t("common.email"),
                  <Mail size={21} />,
                  <input
                    type="email"
                    autoComplete="email"
                    required
                    maxLength={254}
                    value={email}
                    onChange={(e) => setEmail(e.target.value)}
                    placeholder={t("reference.emailPlaceholder")}
                  />,
                )}
              {variant === "verify" && (
                <label className={styles.otpLabel}>
                  <span className={styles.srOnly}>{t("verify.code")}</span>
                  <span className={styles.otp} dir="ltr">
                    <span className={styles.otpSlots} aria-hidden="true">
                      {Array.from({ length: 6 }, (_, i) => (
                        <span data-current={i === code.length} key={i}>
                          {code[i] || ""}
                        </span>
                      ))}
                    </span>
                    <input
                      inputMode="numeric"
                      autoComplete="one-time-code"
                      pattern="[0-9]{6}"
                      maxLength={6}
                      required
                      value={code}
                      onChange={(e) => setCode(e.target.value.replace(/\D/g, "").slice(0, 6))}
                    />
                  </span>
                </label>
              )}
              {hasPassword && passwordField()}
              {isRegistration && passwordField(true)}
              {(isRegistration || isReset) && (
                <div className={styles.rules}>
                  <p>{t("reference.passwordRules")}</p>
                  {rules.map((rule) => (
                    <span key={rule.key} data-pass={rule.pass}>
                      <CheckCircle2 size={15} />
                      {t(`reference.${rule.key}`)}
                    </span>
                  ))}
                </div>
              )}
              {isReset && passwordField(true)}
              {variant === "login" && (
                <div className={styles.options}>
                  <label>
                    <input
                      type="checkbox"
                      checked={remember}
                      onChange={(e) => setRemember(e.target.checked)}
                    />
                    {t("login.remember")}
                  </label>
                  <Link href="/auth/forgot-password">{t("login.forgot")}</Link>
                </div>
              )}
              {isRegistration && (
                <>
                  <label className={styles.consent}>
                    <input
                      type="checkbox"
                      required
                      checked={consent}
                      onChange={(e) => setConsent(e.target.checked)}
                    />
                    <span>
                      {t("reference.agree")}{" "}
                      <Link href="/help/policies#terms">{t("reference.terms")}</Link>{" "}
                      {t("reference.and")}{" "}
                      <Link href="/help/policies#privacy">{t("reference.privacy")}</Link>.
                    </span>
                  </label>
                  <details className={styles.business}>
                    <summary>{t("reference.businessOptions")}</summary>
                    <label>
                      {t("register.customerType")}
                      <select
                        value={customerType}
                        onChange={(e) =>
                          setCustomerType(e.target.value as "individual" | "business")
                        }
                      >
                        <option value="individual">{t("register.individual")}</option>
                        <option value="business">{t("register.business")}</option>
                      </select>
                    </label>
                    {customerType === "business" && (
                      <label>
                        {t("register.companyName")}
                        <input
                          required
                          value={companyName}
                          onChange={(e) => setCompanyName(e.target.value)}
                        />
                      </label>
                    )}
                  </details>
                </>
              )}
              <button className={styles.primary} type="submit">
                {t(`${variant}.submit`)}
              </button>
            </form>
            {variant === "login" && (
              <>
                <p className={styles.footerText}>
                  {t("login.noAccount")}{" "}
                  <Link href="/auth/register">{t("login.registerLink")}</Link>
                </p>
                <div className={styles.divider} />
                <Link className={styles.backLink} href="/">
                  <Back size={19} />
                  {t("common.backToStore")}
                </Link>
              </>
            )}
            {isRegistration && (
              <p className={styles.footerText}>
                {t("register.haveAccount")}{" "}
                <Link href="/auth/login">{t("register.loginLink")}</Link>
              </p>
            )}
            {variant === "verify" && (
              <>
                <button
                  type="button"
                  className={styles.textButton}
                  onClick={() => setNotice(t("verify.previewOnly"))}
                >
                  {t("reference.resend")}
                </button>
                <Link className={styles.backLink} href="/auth/register">
                  {t("reference.changeEmail")}
                </Link>
                <div className={styles.divider} />
                {backLink}
              </>
            )}
            {variant === "forgot" && (
              <>
                <div className={styles.divider} />
                {backLink}
                {resetReady && (
                  <Link className={styles.backLink} href="/auth/reset-password">
                    {t("forgot.openResetPreview")}
                  </Link>
                )}
              </>
            )}
            {isReset && backLink}
            {notice && (
              <p className={styles.notice} role="status">
                {notice}
              </p>
            )}
            <p className={styles.preview}>{t("common.previewNotice")}</p>
          </div>
        </div>
      </section>
    </main>
  );
}
