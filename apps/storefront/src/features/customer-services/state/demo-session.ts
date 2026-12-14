"use client";

import { useSyncExternalStore } from "react";

const key = "souqsmart.demo.session";
function readSession() {
  try {
    return sessionStorage.getItem(key) === "active" || localStorage.getItem(key) === "active";
  } catch {
    return false;
  }
}
function subscribe(refresh: () => void) {
  window.addEventListener("storage", refresh);
  window.addEventListener(key, refresh);
  return () => {
    window.removeEventListener("storage", refresh);
    window.removeEventListener(key, refresh);
  };
}
export function useDemoSession() {
  return useSyncExternalStore(subscribe, readSession, () => false);
}
export function setDemoSession(active: boolean, remember = false) {
  sessionStorage.removeItem(key);
  localStorage.removeItem(key);
  if (active) (remember ? localStorage : sessionStorage).setItem(key, "active");
  window.dispatchEvent(new Event(key));
}
