export function display(value: string | null, type?: string) {
  if (value === null) return 'null';
  if (type === 'Char') {
    const escaped = value === "'" ? "\\'" : JSON.stringify(value).slice(1, -1);
    return "'" + escaped + "'";
  }
  return type === 'String' ? JSON.stringify(value) : value;
}
