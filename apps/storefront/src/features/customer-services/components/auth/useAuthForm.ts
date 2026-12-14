"use client";

import { setDemoSession } from "../../state/demo-session";
import { useState, type FormEvent } from "react";
import { ArrowLeft, ArrowRight } from "lucide-react";
import { useLocale, useTranslations } from "next-intl";
import { useRouter } from "@/i18n/navigation";
import { useCustomerServices } from "../../state/CustomerServicesProvider";
import { validEmail, validText } from "../../../customer-experience/utils/preview-validation";

export type AuthPageVariant = "login" | "register" | "verify" | "forgot" | "reset";

export function useAuthForm({ variant }: { variant: AuthPageVariant }) {
  const t = useTranslations("Auth");
  const router = useRouter();
  const [lit, setLit] = useState(true);
  const locale = useLocale();
  const { authDraft, setAuthDraft } = useCustomerServices();
  const [fullName, setFullName] = useState(authDraft?.fullName ?? "");
  const [email, setEmail] = useState(authDraft?.email ?? "");
  const [customerType, setCustomerType] = useState<"individual" | "business">(
    authDraft?.customerType ?? "individual",
  );
  const [companyName, setCompanyName] = useState("");
  const [password, setPassword] = useState("");
  const [confirmation, setConfirmation] = useState("");
  const [code, setCode] = useState("");
  const [showPassword, setShowPassword] = useState(false);
  const [showConfirmation, setShowConfirmation] = useState(false);
  const [remember, setRemember] = useState(false);
  const [consent, setConsent] = useState(false);
  const [notice, setNotice] = useState("");
  const [resetReady, setResetReady] = useState(false);
  const Back = locale === "ar" ? ArrowRight : ArrowLeft;
  const isRegistration = variant === "register";
  const isReset = variant === "reset";
  const hasPassword = variant === "login" || isRegistration || isReset;
  const rules = [
    { key: "length", pass: password.length >= 8 },
    { key: "uppercase", pass: /[A-Z]/.test(password) },
    ...(isReset ? [{ key: "lowercase", pass: /[a-z]/.test(password) }] : []),
    { key: "number", pass: /[0-9]/.test(password) },
  ];
  function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    setNotice("");
    if (variant !== "verify" && !isReset && !validEmail(email)) {
      setNotice(t("reference.invalidEmail"));
      return;
    }
    if (
      isRegistration &&
      (!validText(fullName, 120) || (customerType === "business" && !validText(companyName, 160)))
    ) {
      setNotice(t("reference.invalidName"));
      return;
    }
    if (isRegistration || isReset) {
      if (!rules.every((rule) => rule.pass)) {
        setNotice(t("reference.passwordRulesError"));
        return;
      }
      if (password !== confirmation) {
        setNotice(t(`${variant}.passwordMismatch`));
        return;
      }
    }
    if (isRegistration) {
      if (!consent) return;
      setPassword("");
      setConfirmation("");
      setAuthDraft({
        email: email.trim(),
        fullName: fullName.trim(),
        customerType,
        flow: "verification",
      });
      router.push("/auth/verify");
    } else if (variant === "forgot") {
      setAuthDraft({
        email: email.trim(),
        fullName: "",
        customerType: "individual",
        flow: "passwordReset",
      });
      setResetReady(true);
      setNotice(t("forgot.previewOnly"));
    } else {
      setPassword("");
      setConfirmation("");
      setCode("");
      if (variant === "login" || variant === "verify") {
        try {
          setDemoSession(true, remember);
        } catch {
          setNotice(t("common.previewNotice"));
          return;
        }
        router.push("/account");
        return;
      }
      setNotice(t(`${variant}.previewOnly`));
    }
  }
  return {
    variant,
    t,
    lit,
    setLit,
    locale,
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
  };
}
export type AuthFormModel = ReturnType<typeof useAuthForm>;
