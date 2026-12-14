// Input checks for local previews. These are not server security controls.
export const MAX_ROOMS = 50;
export const MAX_PLANS = 5;
export const MAX_PLAN_BYTES = 20 * 1024 * 1024;
export const MAX_TOTAL_PLAN_BYTES = 40 * 1024 * 1024;
export function validText(value: string, max: number): boolean {
  return value.trim().length > 0 && value.trim().length <= max;
}
export function validEmail(value: string): boolean {
  return value.length <= 254 && /^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(value.trim());
}
export function validPhone(value: string): boolean {
  const clean = value.trim();
  return (
    /^[+]?\d[\d\s().-]*$/.test(clean) &&
    clean.replace(/\D/g, "").length >= 7 &&
    clean.replace(/\D/g, "").length <= 15
  );
}
export function validOptionalArea(value: string): boolean {
  return (
    value.trim() === "" ||
    (Number.isFinite(Number(value)) && Number(value) > 0 && Number(value) <= 100_000)
  );
}
export function validRooms(
  rooms: { name: string; quantity: number; area: string; notes: string }[],
): boolean {
  return (
    rooms.length > 0 &&
    rooms.length <= MAX_ROOMS &&
    rooms.every(
      (room) =>
        validText(room.name, 100) &&
        Number.isInteger(room.quantity) &&
        room.quantity >= 1 &&
        room.quantity <= 20 &&
        validOptionalArea(room.area) &&
        room.notes.length <= 500,
    )
  );
}
type SelectedFile = { name: string; size: number; type: string };
const planTypes: Record<string, string[]> = {
  pdf: ["application/pdf"],
  dwg: ["application/acad", "application/x-acad", "image/vnd.dwg", "application/octet-stream"],
  jpg: ["image/jpeg"],
  jpeg: ["image/jpeg"],
  png: ["image/png"],
};
export function validPlan(file: SelectedFile): boolean {
  const ext = file.name.split(".").pop()?.toLowerCase() ?? "";
  return (
    file.name.length <= 255 &&
    Number.isFinite(file.size) &&
    file.size > 0 &&
    file.size <= MAX_PLAN_BYTES &&
    !!planTypes[ext] &&
    (file.type === "" || planTypes[ext].includes(file.type))
  );
}
export function selectPlans<T extends SelectedFile>(
  existing: T[],
  incoming: T[],
): { files: T[]; rejected: boolean } {
  const files = [...existing];
  let bytes = existing.reduce((sum, f) => sum + f.size, 0);
  let rejected = false;
  for (const file of incoming) {
    if (
      !validPlan(file) ||
      files.length >= MAX_PLANS ||
      bytes + file.size > MAX_TOTAL_PLAN_BYTES ||
      files.some((f) => f.name === file.name && f.size === file.size)
    ) {
      rejected = true;
      continue;
    }
    files.push(file);
    bytes += file.size;
  }
  return { files, rejected };
}
