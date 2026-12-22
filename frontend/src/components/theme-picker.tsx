"use client";

import { useTheme } from "next-themes";
import { Monitor, Moon, Sun } from "lucide-react";
import { useSyncExternalStore } from "react";

/** The server cannot see the browser preference. Hydration itself supplies the only change. */
const subscribe = () => () => {};

/** Reserves space until hydration so a saved choice is never mislabelled as System. */
export function ThemePicker() {
  const mounted = useSyncExternalStore(subscribe, () => true, () => false);
  const { theme, setTheme } = useTheme();
  const Icon = theme === "dark" ? Moon : theme === "light" ? Sun : Monitor;
  return (
    <label className="relative flex h-10 w-32 items-center">
      <span className="sr-only">Theme</span>
      {mounted && <>
        <Icon aria-hidden className="pointer-events-none absolute left-3 size-4" />
        <select className="control w-full pl-9" value={theme} onChange={event => setTheme(event.target.value)}>
          <option value="system">System</option>
          <option value="light">Light</option>
          <option value="dark">Dark</option>
        </select>
      </>}
    </label>
  );
}
