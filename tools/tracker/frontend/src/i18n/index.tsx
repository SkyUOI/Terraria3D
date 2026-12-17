import React, { createContext, useContext, useState } from "react";
import { en } from "./en";
import { zh, type Dict } from "./zh";

export type Locale = "zh" | "en";

const LOCALE_KEY = "t3d_tracker_locale";

function detectInitialLocale(): Locale {
  const saved = localStorage.getItem(LOCALE_KEY);
  if (saved === "zh" || saved === "en") return saved;
  return navigator.language.toLowerCase().startsWith("zh") ? "zh" : "en";
}

interface I18nCtx {
  locale: Locale;
  setLocale: (loc: Locale) => void;
  t: Dict;
  enumLabel: (group: keyof Dict["enums"], val: string) => string;
  pickName: (zhName: string, enName: string, fallback: string) => string;
}

const Ctx = createContext<I18nCtx | null>(null);

export function I18nProvider({ children }: { children: React.ReactNode }) {
  const [locale, setLocaleState] = useState<Locale>(detectInitialLocale);
  const t = locale === "zh" ? zh : en;

  const setLocale = (loc: Locale) => {
    setLocaleState(loc);
    localStorage.setItem(LOCALE_KEY, loc);
    document.documentElement.lang = loc === "zh" ? "zh-CN" : "en";
  };

  const enumLabel = (group: keyof Dict["enums"], val: string): string => {
    const map = t.enums[group] as Record<string, string> | undefined;
    return (map && map[val]) || val;
  };

  const pickName = (zhName: string, enName: string, fallback: string): string => {
    if (locale === "en") return enName || fallback || zhName;
    return zhName || enName || fallback;
  };

  return (
    <Ctx.Provider value={{ locale, setLocale, t, enumLabel, pickName }}>
      {children}
    </Ctx.Provider>
  );
}

export function useI18n(): I18nCtx {
  const ctx = useContext(Ctx);
  if (!ctx) throw new Error("useI18n must be used inside I18nProvider");
  return ctx;
}
