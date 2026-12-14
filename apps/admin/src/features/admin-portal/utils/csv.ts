// Protect spreadsheet exports from formula interpretation, including leading whitespace/control characters.
export function csvCell(value: string): string {
  const neutralize = /^[\s\u0000-\u001f]*[=+@-]/u.test(value) || /^[\t\r\n]/u.test(value);
  return '"' + (neutralize ? "'" : "") + value.replaceAll('"', '""') + '"';
}
