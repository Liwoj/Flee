// Display a named excerpt from the same C# file that the documentation tests compile.
export function region(source: string, name: string) {
  const lines = source.split(/\r?\n/);
  const start = lines.findIndex(line => line.trim() === '#region ' + name);
  const end = lines.findIndex((line, i) => i > start && line.trim() === '#endregion');
  if (start < 0 || end <= start + 1) throw new Error('Missing C# example: ' + name);
  const indent = lines[start].indexOf('#');
  return lines.slice(start + 1, end).map(line => line.slice(indent)).join('\n');
}
