import { TZDate } from "react-day-picker";

/** Construct a picker value from calendar fields, never by parsing a local or UTC timestamp. */
export function calendarDate(key: string) {
  const [year, month, day] = key.split("-").map(Number);
  return new TZDate(year, month - 1, day, "Indian/Mauritius");
}

/** DayPicker supplies dates in its configured zone; normalise plain Date callbacks too. */
export function calendarKey(date: Date) {
  const local = new TZDate(date.getTime(), "Indian/Mauritius");
  return [local.getFullYear(), String(local.getMonth() + 1).padStart(2, "0"), String(local.getDate()).padStart(2, "0")].join("-");
}

/** Show the selected day in British English, irrespective of the device's time zone. */
export function displayDate(key: string) {
  return calendarDate(key).toLocaleDateString("en-GB", { timeZone: "Indian/Mauritius", dateStyle: "medium" });
}
